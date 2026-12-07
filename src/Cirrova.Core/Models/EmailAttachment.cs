namespace Cirrova.Core.Models;

public record EmailAttachment(string FileName, string ContentType, byte[] Data);
