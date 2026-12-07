namespace Cirrova.Api.Models.Requests;

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
