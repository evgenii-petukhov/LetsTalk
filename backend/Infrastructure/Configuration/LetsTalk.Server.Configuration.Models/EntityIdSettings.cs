namespace LetsTalk.Server.Configuration.Models;

public class EntityIdSettings
{
    /// <summary>The secret that turns database numbers into the ids the app sends out (MySQL only).</summary>
    public string? Key { get; set; }
}
