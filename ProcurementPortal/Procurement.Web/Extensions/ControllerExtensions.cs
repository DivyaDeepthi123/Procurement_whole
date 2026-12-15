using Microsoft.AspNetCore.Mvc;
using Procurement.Models.DTOs;

namespace Procurement.Web.Extensions;

public static class ControllerExtensions
{
    // Stores a service result's message for the next page, where _Alerts shows it once
    // (green on success, red "Error: ..." on failure). Use before RedirectToAction.
    public static void ShowResult(this Controller controller, ServiceResult result) =>
        controller.TempData[result.Success ? "Success" : "Error"] = result.Message;

    // For a form that is shown again after a failed result: puts the message above the form
    // (rendered by <div asp-validation-summary="ModelOnly">).
    public static void AddResultError(this Controller controller, ServiceResult result) =>
        controller.ModelState.AddModelError(string.Empty, result.Message);
}
