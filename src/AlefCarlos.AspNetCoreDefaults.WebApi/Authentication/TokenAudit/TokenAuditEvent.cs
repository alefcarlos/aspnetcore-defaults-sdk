namespace AlefCarlos.AspNetCoreDefaults.WebApi.Authentication.TokenAudit;

internal record TokenAuditEvent(string EventName, DateTime Timestamp, string Issuer, string Azp, string HttpMethod, string HttpPath);
