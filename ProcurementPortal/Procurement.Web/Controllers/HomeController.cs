using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Procurement.Web.ErrorHandling;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    // Shown for exceptions on pages (GlobalExceptionHandler prepares the model) and for empty error
    // responses such as an unknown URL (UseStatusCodePagesWithReExecute). Never shows technical details.
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int? statusCode = null)
    {
        if (HttpContext.Items[GlobalExceptionHandler.PageErrorKey] is ErrorViewModel fromException)
        {
            Response.StatusCode = fromException.StatusCode;
            return View(fromException);
        }

        var status = statusCode ?? 500;
        var model = new ErrorViewModel
        {
            StatusCode = status,
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        };

        switch (status)
        {
            case 401:
                model.Title = "Please sign in";
                model.Message = "You need to sign in to see this page.";
                break;
            case 403:
                model.Title = "Access denied";
                model.Message = "You don't have permission to see this page.";
                break;
            case 404:
                model.Title = "Page not found";
                model.Message = "The page you are looking for doesn't exist or has been moved.";
                break;
        }

        Response.StatusCode = status;
        return View(model);
    }
}
