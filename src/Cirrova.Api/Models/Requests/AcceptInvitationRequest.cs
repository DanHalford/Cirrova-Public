namespace Cirrova.Api.Models.Requests;

public sealed record AcceptInvitationRequest(string Token, string NewPassword);
