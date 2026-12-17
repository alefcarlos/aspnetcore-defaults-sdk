using AlefCarlos.AspNetCoreDefaults.WebApi.Authentication.TokenAudit;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace AlefCarlos.AspNetCoreDefaults.WebApi.Authentication;

public sealed class AuthenticationDefaultsBuilder
{
    public IServiceCollection Services { get; }
    public IHostEnvironment Environment { get; }

    public AuthenticationBuilder Schemes { get; }

    public AuthenticationDefaultsBuilder(IServiceCollection services, IHostEnvironment environment)
    {
        Services = services;
        Environment = environment;

        Schemes = services.AddAuthentication();

        Services.ConfigureOptions<ConfigureAuthorizationDefaultsOption>();
        services.ConfigureOptions<ConfigureAuthorizationOptions>();
        Services.AddSingleton<IAuthorizationPolicyProvider, MultiSchemeAuthorizationPolicyProvider>();

        Services.AddSingleton<TokenAuditChannel>();
        Services.AddSingleton<ITokenAuditWriter, ChannelTokenAuditWriter>();
        Services.AddHostedService<TokenAuditBackgroundService>();
        
        // https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/wiki/App-Context-Switches-in-IdentityModel#donotscrubexceptions
        AppContext.SetSwitch("Switch.Microsoft.IdentityModel.DoNotScrubExceptions", true);
    }

    public AuthenticationDefaultsBuilder AddJwtBearerDefaults()
    {
        //Quandor for development, habilitar uso do dotnet user jwts --scheme dotnet-user-jwts
        if (Environment.IsDevelopment())
        {
            Schemes.AddJwtBearer(AuthenticationDefaults.DotnetUserJwtScheme);
            SetDefaultScheme(AuthenticationDefaults.DotnetUserJwtScheme);
        }

        Services.AddJwtBearerOpenApiTransformers();
        Services.TryAddEnumerable(ServiceDescriptor.Singleton<IPostConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerOptionsDefaults>());

        Services.Configure<HttpLoggingOptions>(options =>
        {
            options.ResponseHeaders.Add("WWW-Authenticate");
        });
        
        return this;
    }

    public AuthenticationDefaultsBuilder SetDefaultScheme(string scheme)
    {
        Services.Configure<AuthenticationOptions>(options =>
        {
            options.DefaultScheme = scheme;
        });

        return this;
    }
}
