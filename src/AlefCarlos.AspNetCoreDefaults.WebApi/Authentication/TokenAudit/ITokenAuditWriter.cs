namespace AlefCarlos.AspNetCoreDefaults.WebApi.Authentication.TokenAudit;

internal interface ITokenAuditWriter
{
    bool TryWrite(TokenAuditEvent auditEvent);
}
