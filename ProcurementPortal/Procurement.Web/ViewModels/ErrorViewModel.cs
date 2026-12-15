namespace Procurement.Web.ViewModels;

public class ErrorViewModel
{
    public string? RequestId { get; set; }

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);

    // HTTP status shown on the page (400, 403, 404, 500, ...).
    public int StatusCode { get; set; } = 500;

    public string Title { get; set; } = "Something went wrong";

    // What went wrong, in words the user understands. Never technical details.
    public string Message { get; set; } = "An unexpected error occurred. Please try again. If it keeps happening, contact the administrator.";
}
