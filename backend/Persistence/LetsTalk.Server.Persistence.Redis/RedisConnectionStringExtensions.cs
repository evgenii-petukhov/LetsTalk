using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace LetsTalk.Server.Persistence.Redis
{
    public static class RedisConnectionStringExtensions
    {
        private const string ConnectionStringName = "Redis";
        private const string PasswordKey = "Redis:Password";

        /// <summary>
        /// Returns the Redis options parsed from the connection string. When <c>Redis:Password</c> is set (for example
        /// through the <c>LetsTalk__Redis__Password</c> environment variable), it wins over a password that the string
        /// already contains.
        /// </summary>
        /// <remarks>
        /// The options are returned, not a string, because the string form cannot hold a password with a comma or "=".
        /// </remarks>
        public static ConfigurationOptions GetRedisConfigurationOptions(this IConfiguration configuration)
        {
            var options = ConfigurationOptions.Parse(configuration.GetConnectionString(ConnectionStringName)!);
            var password = configuration[PasswordKey];

            if (!string.IsNullOrEmpty(password))
            {
                options.Password = password;
            }

            return options;
        }
    }
}
