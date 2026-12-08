namespace SapaBisnis.Application.Common.Models;

public record Error(string Code, string Message, int StatusCode = 400)
{
    public static Error NotFound(string message = "Data tidak ditemukan.") => new("not_found", message, 404);
    public static Error Unauthorized(string message = "Tidak terautentikasi.") => new("unauthorized", message, 401);
    public static Error Forbidden(string message = "Tidak punya akses.") => new("forbidden", message, 403);
    public static Error Validation(string message) => new("validation", message, 400);
    public static Error Conflict(string message) => new("conflict", message, 409);
}
