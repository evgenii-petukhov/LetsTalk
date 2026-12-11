using LetsTalk.Server.API.Attributes;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace LetsTalk.Server.API.GraphQL;

/// <summary>
/// Takes the actions that GraphQL replaces out of the application, so their routes answer 404 and Swagger does not
/// list them (spec 007, D15).
/// </summary>
internal sealed class RemoveMirroredActionsConvention : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        foreach (var controller in application.Controllers)
        {
            var mirrored = controller.Actions
                .Where(action => action.Attributes.OfType<MirroredInGraphQLAttribute>().Any())
                .ToList();

            foreach (var action in mirrored)
            {
                controller.Actions.Remove(action);
            }
        }
    }
}
