using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using System.Threading.Tasks;

public class ControllerAccessHandler : AuthorizationHandler<ControllerAccessRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ControllerAccessRequirement requirement)
    {
        if (context.Resource is HttpContext httpContext)
        {
            var controllerActionDescriptor = httpContext.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();

            if (controllerActionDescriptor != null)
            {
                var controllerName = controllerActionDescriptor.ControllerName;

                if (context.User.IsInRole("Admin") || context.User.HasClaim("Controller", controllerName))
                {
                    context.Succeed(requirement);
                }
            }
        }
        return Task.CompletedTask;
    }
}