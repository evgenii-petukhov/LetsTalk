namespace LetsTalk.Server.API.Attributes;

/// <summary>Marks a REST action that GraphQL offers too, so it is not served in GraphQL mode (spec 007, FR-014).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class MirroredInGraphQLAttribute : Attribute;
