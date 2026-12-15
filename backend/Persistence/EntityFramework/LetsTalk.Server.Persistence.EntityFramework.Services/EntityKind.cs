namespace LetsTalk.Server.Persistence.EntityFramework.Services;

/// <summary>What an id names. The values are part of every issued id, so they never change.</summary>
public enum EntityKind : byte
{
    Account = 1,
    Chat = 2,
    Message = 3,
    LinkPreview = 4
}
