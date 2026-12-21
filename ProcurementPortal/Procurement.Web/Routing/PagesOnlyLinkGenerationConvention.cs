using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Routing;
using Procurement.Web.Controllers.Api;

namespace Procurement.Web.Routing;

// The /api/* controllers share names with the page controllers (Account, Products, Suppliers, ...) and some
// actions too (ChangePassword, ...). Their attribute routes would otherwise win when a page builds a link with
// Url.Action / asp-action / RedirectToAction, sending the browser to the JSON API. This keeps the API endpoints
// reachable but leaves them out of link generation (no API code generates links).
public sealed class PagesOnlyLinkGenerationConvention : IControllerModelConvention
{
    public void Apply(ControllerModel controller)
    {
        if (!typeof(ApiControllerBase).IsAssignableFrom(controller.ControllerType))
            return;

        foreach (var selector in controller.Actions.SelectMany(a => a.Selectors))
            selector.EndpointMetadata.Add(SuppressLinks.Instance);
    }

    private sealed class SuppressLinks : ISuppressLinkGenerationMetadata
    {
        public static readonly SuppressLinks Instance = new();
        public bool SuppressLinkGeneration => true;
    }
}
