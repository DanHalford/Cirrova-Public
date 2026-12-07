namespace Cirrova.Api.Models.Requests;

public sealed record ResetPasswordRequest(string Token, string NewPassword);
