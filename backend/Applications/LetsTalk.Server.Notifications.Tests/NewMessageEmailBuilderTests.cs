using FluentAssertions;
using LetsTalk.Server.Notifications.Services;

namespace LetsTalk.Server.Notifications.Tests;

[TestFixture]
public class NewMessageEmailBuilderTests
{
    private const string Address = "reader@example.com";
    private const string SenderName = "Anna Smith";
    private const int MaxTextElements = 300;
    private const string Ellipsis = "…";
    private const string AppUrl = "https://app.example.com";

    [Test]
    public void Build_WhenTextMessage_ShouldNameTheSenderAndShowTheText()
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, "See you at six", hasImage: false, appUrl: null);

        // Assert
        email.Address.Should().Be(Address);
        email.Subject.Should().Be("New message from Anna Smith");
        email.PlainText.Should().Contain("Anna Smith").And.Contain("See you at six").And.NotContain("picture");
        email.Html.Should().Contain("Anna Smith").And.Contain("See you at six").And.NotContain("picture");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  \r\n ")]
    public void Build_WhenPictureWithoutText_ShouldSayThatAPictureWasSentAndShowNoText(string? text)
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, text, hasImage: true, appUrl: null);

        // Assert
        email.Subject.Should().Be("New picture from Anna Smith");
        email.PlainText.Should().Contain("Anna Smith sent you a picture.").And.NotContain("The message includes a picture.");
        email.Html.Should().Contain("Anna Smith sent you a picture.").And.NotContain("<blockquote");
    }

    [Test]
    public void Build_WhenPictureWithText_ShouldShowTheTextAndMentionThePicture()
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, "Look at this", hasImage: true, appUrl: null);

        // Assert
        email.Subject.Should().Be("New message from Anna Smith");
        email.PlainText.Should().Contain("Look at this").And.Contain("The message includes a picture.");
        email.Html.Should().Contain("Look at this").And.Contain("The message includes a picture.");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Build_WhenTheSenderHasNoName_ShouldSaySomeone(string? name)
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, name, "Hello", hasImage: false, appUrl: null);

        // Assert
        email.Subject.Should().Be("New message from Someone");
        email.PlainText.Should().Contain("Someone");
        email.Html.Should().Contain("Someone");
    }

    [Test]
    public void Build_WhenTheNameHasControlCharacters_ShouldKeepThemOutOfTheSubject()
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, "Anna\r\nBcc: someone@example.com", "Hello", hasImage: false, appUrl: null);

        // Assert
        email.Subject.Should().NotContainAny("\r", "\n");
        email.Subject.Should().StartWith("New message from Anna");
    }

    [Test]
    public void Build_WhenTheTextHasMarkup_ShouldEscapeItInTheHtmlAndKeepItInThePlainText()
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, "<i>Mallory</i>", "<b>hi</b> & \"bye\" 'now'", hasImage: false, appUrl: null);

        // Assert
        email.Html.Should().Contain("&lt;b&gt;hi&lt;/b&gt; &amp; &quot;bye&quot; &#39;now&#39;");
        email.Html.Should().Contain("&lt;i&gt;Mallory&lt;/i&gt;").And.NotContain("<b>").And.NotContain("<i>");
        email.PlainText.Should().Contain("<b>hi</b> & \"bye\" 'now'");
    }

    [Test]
    public void Build_WhenTheAppUrlIsSet_ShouldLinkTheWordInTheHtmlAndShowTheAddressInThePlainText()
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, "Hello", hasImage: false, AppUrl);

        // Assert
        email.Html.Should().Contain("<p>Open <a href=\"https://app.example.com/\">LetsTalk</a> to reply.</p>");
        email.PlainText.Should().Contain("Open LetsTalk to reply: https://app.example.com/").And.NotContain("<a ");
    }

    [Test]
    public void Build_WhenTheAppUrlHasCharactersThatMatterInHtml_ShouldEscapeItInTheAttribute()
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, "Hello", hasImage: false, "https://app.example.com/?a=1&b=\"2\"");

        // Assert
        email.Html.Should().Contain("a=1&amp;b=").And.NotContain("b=\"2\"");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("/relative/path")]
    [TestCase("not a url")]
    [TestCase("javascript:alert(1)")]
    [TestCase("ftp://files.example.com")]
    public void Build_WhenTheAppUrlIsMissingOrNotHttp_ShouldBuildTheLineWithoutALink(string? appUrl)
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, "Hello", hasImage: false, appUrl);

        // Assert
        email.Html.Should().Contain("<p>Open LetsTalk to reply.</p>").And.NotContain("<a ").And.NotContain("href");
        email.PlainText.Should().Contain("Open LetsTalk to reply.").And.NotContain("reply:");
    }

    [Test]
    public void Build_WhenTheTextHasAUrl_ShouldShowItAsTextWithoutALink()
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, "look https://example.com/a?b=1&c=2", hasImage: false, appUrl: null);

        // Assert
        email.Html.Should().Contain("https://example.com/a?b=1&amp;c=2").And.NotContain("<a ").And.NotContain("href");
        email.PlainText.Should().Contain("https://example.com/a?b=1&c=2");
    }

    [Test]
    public void Build_WhenTheTextHasLineBreaks_ShouldKeepThemInBothParts()
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, "one\r\ntwo\nthree", hasImage: false, appUrl: null);

        // Assert
        email.Html.Should().Contain("one<br>two<br>three");
        email.PlainText.Should().Contain("one\ntwo\nthree");
    }

    [Test]
    public void Build_WhenTheTextIsAsLongAsTheLimit_ShouldNotCutIt()
    {
        // Arrange
        var text = new string('x', MaxTextElements);

        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, text, hasImage: false, appUrl: null);

        // Assert
        email.PlainText.Should().Contain(text).And.NotContain(Ellipsis);
        email.Html.Should().Contain(text).And.NotContain(Ellipsis);
    }

    [Test]
    public void Build_WhenTheTextIsLongerThanTheLimit_ShouldCutItAndAddAnEllipsis()
    {
        // Arrange
        var text = new string('x', MaxTextElements + 100);

        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, text, hasImage: false, appUrl: null);

        // Assert
        email.PlainText.Should().Contain(new string('x', MaxTextElements) + Ellipsis).And.NotContain(new string('x', MaxTextElements + 1));
        email.Html.Should().Contain(new string('x', MaxTextElements) + Ellipsis).And.NotContain(new string('x', MaxTextElements + 1));
    }

    [TestCase("😀")]
    [TestCase("❤️")]
    [TestCase("👍🏽")]
    [TestCase("🇫🇮")]
    public void Build_WhenAnEmojiIsAtTheLimit_ShouldKeepItWholeAndCutAfterIt(string emoji)
    {
        // Arrange
        var text = new string('a', MaxTextElements - 1) + emoji + "bbb";

        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, text, hasImage: false, appUrl: null);

        // Assert
        email.PlainText.Should().Contain(emoji + Ellipsis).And.NotContain("bbb");
        email.Html.Should().Contain(emoji + Ellipsis);
        HasBrokenSurrogate(email.PlainText).Should().BeFalse();
        HasBrokenSurrogate(email.Html).Should().BeFalse();
    }

    [Test]
    public void Build_WhenTheTextHasEmojis_ShouldKeepThemUnchangedInBothParts()
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, "😀 ❤️ 🇫🇮", hasImage: false, appUrl: null);

        // Assert
        email.PlainText.Should().Contain("😀 ❤️ 🇫🇮");
        email.Html.Should().Contain("😀 ❤️ 🇫🇮");
    }

    [Test]
    public void Build_WhenThereIsNeitherTextNorPicture_ShouldStillBuildAnEmail()
    {
        // Act
        var email = NewMessageEmailBuilder.Build(Address, SenderName, null, hasImage: false, appUrl: null);

        // Assert
        email.Subject.Should().Be("New message from Anna Smith");
        email.PlainText.Should().Contain("Anna Smith");
    }

    private static bool HasBrokenSurrogate(string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            if (char.IsHighSurrogate(value[i]) && (i + 1 >= value.Length || !char.IsLowSurrogate(value[i + 1])))
            {
                return true;
            }

            if (char.IsLowSurrogate(value[i]) && (i == 0 || !char.IsHighSurrogate(value[i - 1])))
            {
                return true;
            }
        }

        return false;
    }
}
