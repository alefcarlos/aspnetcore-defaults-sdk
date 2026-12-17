# AspNetCoreDefaults.WebApi 🔧

Biblioteca de convenções e extensões para padronizar Web APIs ASP.NET Core (OpenAPI, ProblemDetails, health checks, logging, OpenTelemetry e autenticação/autorização).

## Objetivo
Fornecer um conjunto mínimo e opinativo de defaults para projetos Web API, facilitando:
- padronização de endpoints (health, alive, app-info e log-level em runtime)
- integração e configuração de OpenAPI (via `Microsoft.AspNetCore.OpenApi` + `Scalar.AspNetCore`)
- tratamento de erros com `ProblemDetails`
- configuração de logging HTTP e filtros para endpoints sensíveis
- instrumentação OpenTelemetry (logging, tracing e métricas)
- configuração de autenticação JWT Bearer e autorização multi-scheme

## APIs principais

- `WebApplicationBuilder AddWebApiDefaults(this WebApplicationBuilder builder, Action<ApplicationMetadata>? configureApp = null)`
  - chama `AddDefaults(configureApp)` (metadados da aplicação, telemetria, health checks, logging, service discovery)
  - adiciona `JsonStringEnumConverter` às opções de JSON
  - adiciona `ProblemDetails`
  - registra `OpenApiInfo` a partir de `ApplicationMetadata` (título e versão)
  - registra o transformador de OpenAPI (`OpenApiInfoTransformer`)

- `void UseProblemDetailsWithDefaults(this WebApplication app)`
  - configura `UseExceptionHandler()` e `UseStatusCodePages()`
  - habilita `UseDeveloperExceptionPage()` em `Development`

- `WebApplication MapDefaultWebApiEndpoints(this WebApplication app)`
  - mapeia endpoints padrão via `MapDefaultEndpoints()`: `/health`, `/alive`, `/app-info` e os endpoints de log-level em runtime
  - mapeia OpenAPI (`MapOpenApi()`) e referência de API (`MapScalarApiReference("/docs")`)

- `WebApplication MapDefaultEndpoints(this WebApplication app)` (do pacote base)
  - configuração de health checks:
    - `/health` → readiness (todos os checks)
    - `/alive` → liveness (apenas checks com tag `"live"`)
  - `GET /app-info` → retorna `AppInformation` (nome da aplicação, nome do ambiente e configurações em runtime), sem `ExcludeFromDescription()`
  - `POST /log-level:test` → escreve uma mensagem de log em cada nível (trace, debug, information, warning, error)
  - `POST /log-level:changelevel` → altera em runtime o log level default (`Logging:LogLevel:Default` e `Logging:Console:LogLevel:Default`) a partir de um valor de `LogLevel` no corpo da requisição

## Metadados da aplicação
- `ApplicationMetadata` (de `Microsoft.Extensions.AmbientMetadata`) é vinculado da seção `ambientmetadata:application`, com validação de data annotations e `ValidateOnStart`.
- `ApplicationName`: usa o valor configurado; se vazio, usa `IHostEnvironment.ApplicationName`. A variável de ambiente `OTEL_SERVICE_NAME` sobrescreve esse valor.
- `BuildVersion`: obtida de `AssemblyInformationalVersionAttribute` (com `/` e `:` substituídos) ou, na ausência, da versão do assembly; fallback `0.1.0+{ApplicationName}`.
- `EnvironmentName`: vem de `IHostEnvironment.EnvironmentName`.
- O callback opcional `configureApp` é executado durante a configuração e permite ajustar os metadados:

```csharp
builder.AddWebApiDefaults(metadata =>
{
    metadata.ApplicationName = "minha-api";
});
```

## Integração OpenAPI
- `OpenApiInfo` é exposto via `IOptions<OpenApiInfo>`; o pacote registra uma configuração que popula `Title` com `ApplicationName` e `Version` com `BuildVersion`.
- O `OpenApiInfoTransformer` atribui `document.Info = options.Value`.
- A documentação pública fica disponível em `/docs` (usando `Scalar.AspNetCore`) e o documento OpenAPI em `/openapi/{documentName}.json` (por padrão `/openapi/v1.json`).
- `MapOpenApi()` é mapeado independentemente do ambiente; restrinja o acesso em produção conforme a necessidade do projeto.

### Configurando `OpenApiInfo` via DI
Você pode personalizar o `OpenApiInfo` registrando sua própria configuração com `services.Configure<OpenApiInfo>(...)`. As configurações são aplicadas quando o documento OpenAPI é gerado.

```csharp
// Exemplo: adicionar descrição e contato
builder.Services.Configure<OpenApiInfo>(opts =>
{
    opts.Description = "Descrição detalhada da API";
    opts.Contact = new OpenApiContact { Name = "Equipe X", Email = "team@example.com" };
});
```

## Logging e filtros
- `AddHttpLoggingDefaults()` habilita `HttpLogging` com `RequestPropertiesAndHeaders | ResponsePropertiesAndHeaders | Duration` e `CombineLogs = true`.
- `FilterRequestLoggingInterceptor` reduz logs (define `HttpLoggingFields.None`) para os endpoints `/metrics`, `/health`, `/alive` e `/docs` (comparação por prefixo de segmento de path).
- Ao chamar `AddJwtBearerDefaults()`, o header de resposta `WWW-Authenticate` também é incluído nos logs HTTP (`HttpLoggingOptions.ResponseHeaders`).
- Recomenda-se chamar `app.UseHttpLogging()` no pipeline quando apropriado (ex.: em staging/production conforme níveis de log).

## OpenTelemetry
- Instrumentação adicionada por padrão:
  - métricas: ASP.NET Core, HttpClient e Runtime
  - traces: ASP.NET Core e HttpClient
  - logs: `AddOpenTelemetry` com `IncludeFormattedMessage = true` e `IncludeScopes = true`
- O source de traces registrado é `builder.Environment.ApplicationName` (não é alterado por `OTEL_SERVICE_NAME`; essa variável afeta apenas `ApplicationMetadata.ApplicationName`).
- Requisições para `/health`, `/alive` e `/docs` são excluídas do tracing ASP.NET Core.
- Para habilitar o exporter OTLP, defina `OTEL_EXPORTER_OTLP_ENDPOINT`; quando presente (não vazio), o exporter OTLP é registrado automaticamente.

## Health checks
- `AddDefaultHealthChecks()` adiciona o check `self` (tagged `live`) que garante liveness por padrão.
- Para readiness/live customizados, adicione checks à coleção `IHealthChecksBuilder` com tags apropriadas.

## Autenticação e autorização

O `builder.Authentication` expõe um `AuthenticationDefaultsBuilder` que facilita a configuração de autenticação com suporte a múltiplos esquemas. Em cenários sem `WebApplicationBuilder`, use `services.AddAuthenticationDefaults(environment)`.

Ao criar o builder (seja por `builder.Authentication` ou `AddAuthenticationDefaults`), já são registrados:
- `services.AddAuthentication()` (disponível em `Schemes`)
- configuração dos defaults de autorização e do `DefaultPolicy`
- `MultiSchemeAuthorizationPolicyProvider` como `IAuthorizationPolicyProvider`

Ainda é necessário chamar `builder.Services.AddAuthorization()` para registrar os serviços de autorização.

### Registro do `dotnet-user-jwts` (desenvolvimento)

```csharp
builder.Authentication
    .AddJwtBearerDefaults();
```

Em `Development`, o `AddJwtBearerDefaults()` registra o esquema JWT Bearer com o nome `dotnet-user-jwts` e o define como `DefaultScheme`. Em ambientes diferentes de `Development`, **nenhum esquema é registrado** — você deve registrar seu próprio esquema e definir o padrão (veja abaixo).

Após o registro em Development, gere tokens de teste com:

```bash
dotnet user-jwts create --scheme dotnet-user-jwts
```

O `--scheme` é necessário para que a ferramenta crie a infraestrutura de user-secrets associada ao scheme correto.

### Defaults aplicados aos esquemas JWT Bearer

`AddJwtBearerDefaults()` registra um `IPostConfigureOptions<JwtBearerOptions>` (via `TryAddEnumerable`) que se aplica a **todos** os esquemas JwtBearer nomeados, independentemente do ambiente:

- `RefreshInterval` é definido como 12 horas.
- `OnTokenValidated` é encadeado ao handler existente (o handler definido pelo usuário continua sendo executado).
- `TokenValidationParameters.ValidAudience` é definido como `ApplicationMetadata.ApplicationName`, **sobrescrevendo** qualquer audiência configurada previamente no esquema. Ou seja, o token precisa ter `aud` igual ao nome da aplicação (ou ao valor de `OTEL_SERVICE_NAME`, que sobrescreve `ApplicationName`).
- O header `WWW-Authenticate` é adicionado aos response headers do HttpLogging.
- O switch `AppContext` `Switch.Microsoft.IdentityModel.DoNotScrubExceptions` é definido como `true` na criação do `AuthenticationDefaultsBuilder`, fazendo com que exceções da biblioteca IdentityModel incluam detalhes completos. Avalie o impacto de segurança em produção.

O método também registra os transformadores de OpenAPI para JWT Bearer (veja a seção de OpenAPI abaixo).

### Schemes customizados

O `AuthenticationDefaultsBuilder.Schemes` é um `AuthenticationBuilder` — você pode registrar outros esquemas livremente. Note que `AddCookie` e outros handlers exigem os pacotes correspondentes.

```csharp
var authentication = builder.Authentication
    .AddJwtBearerDefaults();

authentication.Schemes.AddJwtBearer("external", options =>
{
    options.Authority = "https://id.example.com";
});

authentication.Schemes.AddJwtBearer("internal", options =>
{
    options.Authority = "https://internal-id.example.com";
});

authentication.SetDefaultScheme("external");
```

Como o post-configure de `JwtBearerOptions` é registrado pelo `AddJwtBearerDefaults()`, todos os esquemas JwtBearer adicionados após essa chamada também recebem os defaults (audiência, refresh interval, encadeamento de `OnTokenValidated`). Registre todos os esquemas na inicialização, antes da primeira resolução de autorização.

### Autorização multi-scheme

Quando existe pelo menos um esquema registrado em `AuthenticationOptions.Schemes`, os defaults de autorização passam a considerar todos os esquemas:

- **`DefaultPolicy`** (`ConfigureAuthorizationOptions`): recebe todos os esquemas registrados via `AddAuthenticationSchemes(...)`, mantendo os requisitos já existentes (por exemplo, `RequireAuthenticatedUser`). Assim, um endpoint com `.RequireAuthorization()` sem política nomeada aceita qualquer um dos esquemas registrados.
- **Políticas nomeadas** (`MultiSchemeAuthorizationPolicyProvider`):
  - política sem esquemas explícitos → recebe todos os esquemas registrados;
  - política com esquemas explícitos → recebe o esquema `dotnet-user-jwts` adicionalmente, **somente** se ele estiver registrado (ou seja, em `Development` com `AddJwtBearerDefaults()`) e ainda não estiver na política;
  - política inexistente → retorna `null` (o ASP.NET Core aplica a `DefaultPolicy`).
- Os defaults **não** configuram `FallbackPolicy`; endpoints sem `RequireAuthorization()`/`[Authorize]` continuam anônimos.

Esses comportamentos são controlados por `AuthorizationDefaultsOption.EnableMultiSchemeDefaultPolicy`. Na implementação atual, esse valor é definido automaticamente como `true` por um post-configure sempre que há ao menos um esquema registrado (`Schemes.Any()`), sobrescrevendo qualquer valor atribuído via `Configure<AuthorizationDefaultsOption>`.

```csharp
// Endpoint aceita qualquer esquema registrado
app.MapGet("/ping", () => "pong").RequireAuthorization();

// Política nomeada: recebe todos os esquemas (ou "dotnet-user-jwts" adicionalmente, se houver esquemas explícitos)
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("admin", policy =>
        policy.RequireRole("admin"));
});
```

### OpenAPI com Bearer

`AddJwtBearerDefaults()` registra os transformadores de OpenAPI **apenas para o documento `"v1"`** (`Configure<OpenApiOptions>("v1", ...)`):

- `BearerSecuritySchemeTransformer`: se existir algum esquema cujo handler seja `JwtBearerHandler`, adiciona o esquema de segurança `Bearer` (HTTP, bearer, header, `BearerFormat = "Json Web Token"`). O dicionário `Components.SecuritySchemes` é substituído pelo dicionário com apenas esse esquema.
- `BearerAuthOperationTransformer`: para operações cujo endpoint possua metadados `IAuthorizeData` (por exemplo, `.RequireAuthorization()` ou `[Authorize]`), adiciona o requisito de segurança referenciando `Bearer`.

### Por que usar?

- Integração direta com `dotnet user-jwts` em Development
- Documentação OpenAPI (`Bearer`) gerada automaticamente para endpoints autorizados (documento `v1`)
- Autorização multi-scheme configurada por padrão para `DefaultPolicy` e políticas nomeadas
- Defaults consistentes para audiência, refresh de metadados e logging de `WWW-Authenticate`

## Exemplo rápido (Program.cs)
```csharp
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Configura defaults opinativos para WebApi (telemetria, logging, health checks, OpenAPI)
builder.AddWebApiDefaults();


// Personalize OpenAPI se desejar
builder.Services.Configure<OpenApiInfo>(opts => opts.Description = "Descrição detalhada da API");

var app = builder.Build();

app.UseHttpLogging();
app.UseProblemDetailsWithDefaults();

app.MapGet("/", () => new { Message = "Hello, World!" }).WithName("HelloWorld");

// Mapeia endpoints padrão + OpenAPI + docs
app.MapDefaultWebApiEndpoints();

app.Run();
```


## Padrão Result

Este projeto adota o *Result Pattern* usando a biblioteca **Ardalis.Result** (e o pacote `Ardalis.Result.AspNetCore`) para padronizar retornos de operações e facilitar a tradução para respostas HTTP sem lançar exceções para fluxos esperados.

### Por que usar ✅
- Evita o uso excessivo de exceções para fluxos esperados (ex.: não encontrado, validação).
- Torna o comportamento das APIs previsível e testável.
- Facilita mapeamento consistente para códigos HTTP, body de erro (ProblemDetails) e documentação (Swagger/OpenAPI).

### Integração no projeto 🔧

- Já incluímos `Ardalis.Result` e `Ardalis.Result.AspNetCore` nas dependências (veja `Directory.Packages.props` / metapacote).

### Exemplos (baseados no sample Todo) 💡

Minimal API endpoint (exemplo simplificado):
```csharp
app.MapPost("/todos", async (IMediator mediator, CreateTodoRequest request) =>
{
    var result = await mediator.Send(new CreateTodoCommand(request.Name));
    return result.ToCreatedResult();
});
```

Handler (use case) retornando Result:
```csharp
public class CreateTodoHandler : ICommandHandler<CreateTodoCommand, Result>
{
    public async ValueTask<Result> Handle(CreateTodoCommand command, CancellationToken cancellationToken)
    {
        // lógica de criação
        return Result.Success();
    }
}
```

## Como referenciar
- Adicione referência ao projeto `src/AlefCarlos.AspNetCoreDefaults.WebApi` ou ao metapacote `src/metapackages/AlefCarlos.AspNetCoreDefaults.WebApi.All`.
- Chame `builder.AddWebApiDefaults()` na construção da aplicação e `app.MapDefaultWebApiEndpoints()` no pipeline.

## Run & Debug (amostra)
- `samples/webapi-default.cs` exemplifica a integração completa. Use `dotnet run` e verifique `/health`, `/alive`, `/app-info`, `/docs` e `/openapi/v1.json`.
- `samples/webapi-default.run.json` define `ASPNETCORE_ENVIRONMENT=Development` e a URL `http://sample-api.dev.localhost:5000`.
- Para testar o endpoint protegido `/ping`, gere um token com `dotnet user-jwts create --scheme dotnet-user-jwts` e envie no header `Authorization: Bearer <token>` (há um exemplo em `samples/run.http`).

## Considerações e boas práticas
- Configure níveis de logging via `appsettings.*.json` para controlar dados sensíveis em produção.
- Teste traces e métricas em ambiente de staging antes de habilitar OTLP em produção.
- Em produção, sempre registre um esquema de autenticação explícito e defina o esquema padrão; `AddJwtBearerDefaults()` sozinho só registra esquema em `Development`.
- Garanta que a audiência dos tokens emitidos corresponda ao `ApplicationName` (ou ao valor de `OTEL_SERVICE_NAME`), pois `ValidAudience` é sobrescrito pelos defaults.
- Avalie o uso de `Switch.Microsoft.IdentityModel.DoNotScrubExceptions` em produção, pois exceções detalhadas podem expor informações sensíveis em logs/respostas.
