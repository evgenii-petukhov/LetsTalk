using FluentAssertions;
using LetsTalk.Server.Configuration.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace LetsTalk.Server.Email.Tests;

[TestFixture]
public class EmailBackgroundServiceTests
{
    private const string Address = "reader@example.com";
    private const string Subject = "Your sign-in code";
    private const string PlainText = "the code is 123456";
    private const string Html = "<p>the code is 123456</p>";
    private const string OtherAddress = "other@example.com";
    private const int MaxAttempts = 3;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    private FakeTimeProvider _time = null!;
    private ListLogger _logger = null!;
    private FakeSender _sender = null!;
    private ChannelEmailQueue _queue = null!;
    private TestableEmailBackgroundService? _service;
    private Task? _run;
    private CancellationTokenSource _stopping = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new FakeTimeProvider();
        _logger = new ListLogger();
        _sender = new FakeSender(_time);
        _stopping = new CancellationTokenSource();
        _service = null;
        _run = null;
    }

    [TearDown]
    public async Task TearDown()
    {
        await _stopping.CancelAsync();
        if (_run != null)
        {
            await _run.WaitAsync(WaitLimit);
        }

        _service?.Dispose();
        _stopping.Dispose();
    }

    [Test]
    public async Task ExecuteAsync_WhenMessageIsQueued_ShouldSendItOnce()
    {
        // Arrange
        Start();

        // Act
        await _queue.EnqueueAsync(Message(Address), CancellationToken.None);
        await AdvanceUntilAsync(() => _sender.Calls >= 1);
        await AdvanceForAsync(TimeSpan.FromMinutes(1));

        // Assert
        _sender.Calls.Should().Be(1);
        _sender.Messages.Single().Should().Be(Message(Address));
    }

    [Test]
    public async Task ExecuteAsync_WhenFirstAttemptFails_ShouldRetryAfterTheDelay()
    {
        // Arrange
        _sender.Behavior = (call, _, _) => call == 1 ? throw new InvalidOperationException("refused") : Task.CompletedTask;
        Start();
        var queuedAt = _time.GetUtcNow();

        // Act
        await _queue.EnqueueAsync(Message(Address), CancellationToken.None);
        await AdvanceUntilAsync(() => _sender.Calls >= 2);

        // Assert
        _sender.Messages.Should().HaveCount(2).And.AllBeEquivalentTo(Message(Address));
        (_sender.Times[1] - queuedAt).Should().BeGreaterThanOrEqualTo(RetryDelay);
    }

    [Test]
    public async Task ExecuteAsync_WhenAttemptsKeepFailing_ShouldDoubleTheDelayBetweenAttempts()
    {
        // Arrange
        _sender.Behavior = (call, _, _) => call < MaxAttempts ? throw new InvalidOperationException("refused") : Task.CompletedTask;
        Start();

        // Act
        await _queue.EnqueueAsync(Message(Address), CancellationToken.None);
        await AdvanceUntilAsync(() => _sender.Calls >= MaxAttempts);

        // Assert, the first wait is the delay, the second is twice as long
        var firstGap = _sender.Times[1] - _sender.Times[0];
        var secondGap = _sender.Times[2] - _sender.Times[1];
        firstGap.Should().BeGreaterThanOrEqualTo(RetryDelay).And.BeLessThan(RetryDelay * 2);
        secondGap.Should().BeGreaterThanOrEqualTo(RetryDelay * 2).And.BeLessThan(RetryDelay * 3);
    }

    [Test]
    public async Task ExecuteAsync_WhenAllAttemptsFail_ShouldLogOneErrorAndSendTheNextMessage()
    {
        // Arrange
        _sender.Behavior = (_, message, _) =>
            message.Address == Address ? throw new InvalidOperationException("refused") : Task.CompletedTask;
        Start();

        // Act
        await _queue.EnqueueAsync(Message(Address), CancellationToken.None);
        await _queue.EnqueueAsync(Message(OtherAddress), CancellationToken.None);
        await AdvanceUntilAsync(() => _sender.Messages.Any(message => message.Address == OtherAddress));

        // Assert
        _sender.Messages.Count(message => message.Address == Address).Should().Be(MaxAttempts);
        _logger.Entries.Count(entry => entry.Level == LogLevel.Error).Should().Be(1);
        _logger.Entries.Count(entry => entry.Level == LogLevel.Warning).Should().Be(MaxAttempts - 1);
    }

    [Test]
    public async Task ExecuteAsync_WhenAnAttemptHangs_ShouldCancelItAfterTheTimeoutAndTryAgain()
    {
        // Arrange
        _sender.Behavior = async (call, _, token) =>
        {
            if (call == 1)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
        };
        Start();

        // Act
        await _queue.EnqueueAsync(Message(Address), CancellationToken.None);
        await AdvanceUntilAsync(() => _sender.Calls >= 2);

        // Assert
        (_sender.Times[1] - _sender.Times[0]).Should().BeGreaterThanOrEqualTo(EmailBackgroundService.AttemptTimeout);
    }

    [Test]
    public async Task ExecuteAsync_WhenAnAttemptFails_ShouldNotLogTheAddressTheSubjectOrTheBody()
    {
        // Arrange, a mail library may put the address into its error text
        _sender.Behavior = (_, _, _) => throw new InvalidOperationException($"rejected {Address}: {PlainText}");
        Start();

        // Act
        await _queue.EnqueueAsync(Message(Address), CancellationToken.None);
        await AdvanceUntilAsync(() => _logger.Entries.Any(entry => entry.Level == LogLevel.Error));

        // Assert
        _logger.Entries.Should().NotBeEmpty();
        _logger.Entries.Select(entry => entry.Message).Should().AllSatisfy(text =>
            text.Should().NotContain(Address).And.NotContain(Subject).And.NotContain(PlainText).And.NotContain(Html));
    }

    [Test]
    public async Task ExecuteAsync_WhenAMessageIsSent_ShouldLogOneInformationLineWithoutTheAddress()
    {
        // Arrange
        Start();

        // Act
        await _queue.EnqueueAsync(Message(Address), CancellationToken.None);
        await AdvanceUntilAsync(() => _logger.Entries.Any(entry => entry.Level == LogLevel.Information));

        // Assert
        var lines = _logger.Entries.Where(entry => entry.Level == LogLevel.Information).ToList();
        lines.Should().ContainSingle();
        lines[0].Message.Should().NotContain(Address);
        _logger.Entries.Should().NotContain(entry => entry.Level >= LogLevel.Warning);
    }

    [Test]
    public async Task ExecuteAsync_WhenStoppedWhileIdle_ShouldEndQuickly()
    {
        // Arrange
        Start();

        // Act
        await _stopping.CancelAsync();
        await _run!.WaitAsync(WaitLimit);

        // Assert
        _run.IsCompletedSuccessfully.Should().BeTrue();
    }

    [Test]
    public async Task ExecuteAsync_WhenStoppedDuringARetryWait_ShouldEndWithoutSendingAgain()
    {
        // Arrange
        _sender.Behavior = (_, _, _) => throw new InvalidOperationException("refused");
        Start();
        await _queue.EnqueueAsync(Message(Address), CancellationToken.None);
        await _sender.WaitForCallsAsync(1);

        // Act
        await _stopping.CancelAsync();
        await _run!.WaitAsync(WaitLimit);

        // Assert
        _run.IsCompletedSuccessfully.Should().BeTrue();
        _sender.Calls.Should().Be(1);
    }

    private static EmailMessage Message(string address) => new(address, Subject, PlainText, Html);

    private void Start()
    {
        var settings = Options.Create(new EmailSettings { MaxAttempts = MaxAttempts, RetryDelay = RetryDelay });
        _queue = new ChannelEmailQueue(settings);
        _service = new TestableEmailBackgroundService(_queue, _sender, settings, _time, _logger);
        _run = _service.RunAsync(_stopping.Token);
    }

    // The job registers its timers on the fake clock after it has started waiting, so the clock is moved in small
    // steps with a short real pause between them instead of once, which could happen before the timer exists.
    private async Task AdvanceUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + WaitLimit;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail("The condition was not met in time.");
            }

            _time.Advance(Step);
            await Task.Delay(2);
        }
    }

    private async Task AdvanceForAsync(TimeSpan duration)
    {
        for (var elapsed = TimeSpan.Zero; elapsed < duration; elapsed += Step)
        {
            _time.Advance(Step);
            await Task.Delay(1);
        }
    }

    private sealed class TestableEmailBackgroundService(
        ChannelEmailQueue queue,
        IEmailSender sender,
        IOptions<EmailSettings> options,
        TimeProvider timeProvider,
        ILogger<EmailBackgroundService> logger) : EmailBackgroundService(queue, sender, options, timeProvider, logger)
    {
        public Task RunAsync(CancellationToken cancellationToken) => ExecuteAsync(cancellationToken);
    }

    private sealed class FakeSender(TimeProvider time) : IEmailSender
    {
        private readonly object _lock = new();
        private readonly List<EmailMessage> _messages = [];
        private readonly List<DateTimeOffset> _times = [];
        private readonly SemaphoreSlim _called = new(0);

        public Func<int, EmailMessage, CancellationToken, Task> Behavior { get; set; } = (_, _, _) => Task.CompletedTask;

        public int Calls
        {
            get { lock (_lock) { return _messages.Count; } }
        }

        public IReadOnlyList<EmailMessage> Messages
        {
            get { lock (_lock) { return [.. _messages]; } }
        }

        public IReadOnlyList<DateTimeOffset> Times
        {
            get { lock (_lock) { return [.. _times]; } }
        }

        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            int call;
            lock (_lock)
            {
                _messages.Add(message);
                _times.Add(time.GetUtcNow());
                call = _messages.Count;
            }

            _called.Release();
            await Behavior(call, message, cancellationToken);
        }

        public async Task WaitForCallsAsync(int count)
        {
            while (Calls < count)
            {
                await _called.WaitAsync(WaitLimit);
            }
        }
    }

    private sealed class ListLogger : ILogger<EmailBackgroundService>
    {
        private readonly object _lock = new();
        private readonly List<(LogLevel Level, string Message)> _entries = [];

        public IReadOnlyList<(LogLevel Level, string Message)> Entries
        {
            get { lock (_lock) { return [.. _entries]; } }
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            // The exception text is added on purpose: a log that carries the exception would show the address
            var message = formatter(state, exception);
            lock (_lock)
            {
                _entries.Add((logLevel, exception == null ? message : $"{message} {exception.Message}"));
            }
        }
    }
}
