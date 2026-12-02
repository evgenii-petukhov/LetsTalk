using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace LetsTalk.Server.Persistence.Redis
{
    public class RedisConnection(IConfiguration configuration)
    {
        private readonly Lazy<IConnectionMultiplexer> _lazyConnection = new(() =>
        {
            var configurationOptions = configuration.GetRedisConfigurationOptions();
            configurationOptions.AbortOnConnectFail = false;

            return ConnectionMultiplexer.Connect(configurationOptions);
        });

        public virtual IConnectionMultiplexer Connection => _lazyConnection.Value;
    }
}
