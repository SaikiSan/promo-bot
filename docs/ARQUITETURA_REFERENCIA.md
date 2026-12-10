# Arquitetura de referência (padrões extraídos do `viblue_new`)

Fonte analisada: `viblue_new` (solution `ViBlue.sln`, ~900 arquivos `.cs`). Este documento registra **padrões técnicos**, não regras de negócio. Nada de entidades, nomes, integrações ou segredos do projeto de referência foi trazido.

---

## 1. Estrutura da solution

```
ViBlue.sln
global.json                  → SDK 9.0.100, rollForward latestFeature
Directory.Build.props        → net9.0, Nullable, ImplicitUsings, TreatWarningsAsErrors
Directory.Packages.props     → Central Package Management (versões só aqui)
.editorconfig
src/
  Domain/          (ViBlue.Domain)          → sem dependências de projeto
  Contracts/       (ViBlue.Contracts)       → → Domain   (mensagens/commands do RabbitMQ)
  Application/     (ViBlue.Application)     → → Domain, Contracts
  Infrastructure/  (ViBlue.Infrastructure)  → → Application
  API/             (API, Sdk.Web)           → → Infrastructure
tests/
  Domain.UnitTests/
  Application.UnitTests/
  Application.FunctionalTests/
  Infrastructure.IntegrationTests/
docker/                      → composes por ambiente (stage, server), keycloak
```

- Nomes de pasta curtos (`Domain`, `Application`…); `RootNamespace`/`AssemblyName` = `ViBlue.<Camada>` definidos no `.csproj`.
- Cada camada tem `GlobalUsings.cs` e `AssemblyAttributes.cs` (InternalsVisibleTo para testes).

## 2. Domain

- **Organização por feature/agregado**: `Domain/Products/`, `Domain/Stocks/`… Cada pasta contém entidade(s), enums, `XxxErrors`, `XxxReadModel` e as **interfaces de repositório** daquela feature. Base comum em `Domain/_Shared/`.
- **Classe base**: `BaseEntity` (Id `Guid` gerado no construtor, `TenantId`, lista de `DomainEvents` com `AddDomainEvent/ClearDomainEvents`) e `BaseAuditableEntity` (`Created`, `CreatedBy`, `LastModified`, `LastModifiedBy` como `DateTimeOffset`).
- **Id não é tipado** (Guid puro).
- **Construção**: propriedades públicas com `{ get; set; }` e `required`; **factory estática `Create(...)` que retorna `Result<T>`** (Ardalis.Result) com validação de invariantes dentro da entidade (`Result.Invalid(new ValidationError{...})`). Não há construtor privado.
- **Erros de domínio**: `public static class XxxErrors` com `public static readonly Error NotFound = new("Xxx.NotFound", "...")`, onde `Error` é `record Error(string Code, string Name)`.
- **Value Object**: classe abstrata `ValueObject` com `GetEqualityComponents()` (pouco usada).
- **Enums**: simples, um arquivo cada, na pasta da feature.
- **Eventos de domínio**: `BaseEvent : INotification` (MediatR); despachados pelo `UnitOfWork` antes do `SaveChanges`.
- **ReadModels**: `record XxxReadModel : BaseReadModel` com expressões de busca estáticas.
- **Exceções**: `DomainException`, `NotFoundException` (uso residual; o fluxo normal é `Result`).

## 3. CQRS

- **MediatR 12.4.1**, com interfaces próprias em `Application/Common/Messaging/`:
  - `IBaseCommand : IRequest<Result<Guid>>` — todo command retorna o Id.
  - `IQuery<T> : IRequest<Result<T>>` e `IQueryHandler<TQuery,T>`.
- **Organização** por feature em `Application/Features/<Feature>/`:
  ```
  Commands/     XxxCreateCommand.cs   (record, um por arquivo)
  Handlers/     XxxCreateHandler.cs   (internal class, um por arquivo)
  Validators/   XxxCreateValidator.cs
  Queries/      XxxGetByIdQuery.cs    (query + validator + handler no MESMO arquivo)
                XxxQueries.cs         (static class que monta SQL com Dapper.SqlBuilder)
  _Share/       BaseXxxCommand.cs, BaseXxxValidator.cs
  ```
- Nomenclatura: `<Entidade><Ação>Command/Handler/Validator` (ex.: `ProductCategoryCreateCommand`).
- **Command handlers** herdam `BaseHandler<TCommand>` (`Features/_Shared/Handlers`): valida com o `IValidator<T>` injetado, chama `ExecuteAsync` abstrato e converte exceção em `Result.Error`.
- **Writes** via EF Core (repositório + `IUnitOfWork.CommitAsync`); **reads** via **Dapper** com `ISqlConnectionFactory` e SQL escrito à mão (aspas duplas, snake_case).
- **Pipeline behaviors**: `UnhandledExceptionBehavior`, `RequestLoggingBehavior`, `PerformanceBehavior`, `CachingBehavior` (queries `ICacheableQuery` + invalidação via `ICacheInvalidatingRequest`).
- AutoMapper é usado para aplicar command → entidade em updates.

## 4. Validação

- **FluentValidation 11** (`AddValidatorsFromAssemblyContaining<...>()` em `Application/DependencyInjection.cs`).
- **Não há behavior de validação**: o `BaseHandler` executa o validator. Validators de query ficam no arquivo da query.
- Validators base reutilizados com `Include(new BaseXxxValidator())`.
- Validações que precisam do banco usam **`IXxxValidatorRepository`** (`ValidateExistenceAsync`, `ValidateValueUniqueAsync`).

## 5. Retorno de resultados e erros

- **Ardalis.Result 10.1.0** em toda a Application (`Result.Success/Invalid/NotFound/Error/Unavailable`).
- Na API: `result.ToApiResult()` → envelope `ApiResponse<T> { Success, Message, Data, Errors }` com mapeamento de status: Ok→200, Created→201, Invalid→422, NotFound→404, Unavailable→503, demais→400.
- Exceções não tratadas: `CustomExceptionHandler : IExceptionHandler` + `ProblemDetails` (com `requestId` e `traceId`).

## 6. Persistência

- **PostgreSQL** + **EF Core 9** (`Npgsql.EntityFrameworkCore.PostgreSQL` 9.0.1) + **`EFCore.NamingConventions` → `UseSnakeCaseNamingConvention()`** (tabelas e colunas em snake_case, sem atributos).
- Dois contextos: `WriterDbContext` (tracking) e `ReaderDbContext` (NoTracking), expostos por `IWriterDbContext`/`IReaderDbContext`. Na prática, leituras são feitas com Dapper.
- Configuração de entidades: **`IEntityTypeConfiguration<T>`** em `Infrastructure/Data/Configurations/`, aplicadas com `ApplyConfigurationsFromAssembly`.
- **Repository + Unit of Work**: `IBaseRepository<T>` (Get/Add/AddRange/Update/Remove) no Domain; `BaseRepository<T>` em `Infrastructure/Data/Repositories/_Share`; registro automático via **Scrutor** (classes terminadas em `Repository`/`ValidatorRepository`). `UnitOfWork` preenche auditoria, despacha eventos de domínio, faz `SaveChanges` e gerencia transação explícita opcional.
- **Migrations** em `Infrastructure/Data/Migrations` (nome `yyyyMMddHHmmss_Descricao_Em_Snake`), aplicadas no startup **só em Development** por `ApplicationDbContextInitializer` (`InitializeDatabaseAsync`).
- Dapper configurado com `DefaultTypeMap.MatchNamesWithUnderscores = true`.

## 7. API

- **Minimal API**. Um arquivo por recurso em `API/Endpoints/` com `public static class XxxEndpoints` e método de extensão `XxxMapEndpoints(this IEndpointRouteBuilder)`; todos chamados em `WebApplicationExtensions.MapEndpoints()`.
- `MapGroup("/recurso-em-kebab-case")` + `.WithTags`, `.WithOpenApi`, `.Produces...`, `.WithSummary`.
- Handlers de endpoint são métodos estáticos `(ISender sender, ...) => (await sender.Send(cmd)).ToApiResult()`; queries com `[AsParameters]`.
- Sem versionamento. Rotas sem prefixo `/api`.
- **Swashbuckle 7.1 + Scalar 2.2** para documentação. `JsonStringEnumConverter` global. Health check em `/health` (`AddDbContextCheck`).
- `API/DependencyInjection.cs` → `AddWebServices()` (CORS, rate limiter, health checks, ProblemDetails).

## 8. Mensageria

- **MassTransit 8.4.1 + RabbitMQ** (`MassTransit.RabbitMQ`).
- Configuração em `Infrastructure/Extensions/MassTransitExtension.cs`: settings `RabbitMq:{Host,Port,Username,Password}` (classe POCO em `Application/Configurations`), `AddConsumers(assembly)`, `UseDelayedMessageScheduler`, `UseDelayedRedelivery`, `ConfigureEndpoints(context)`. `MassTransitHostOptions.WaitUntilStarted = true`.
- **Contratos** em projeto `Contracts` como `record` (`Contracts/Messages/<Feature>/`, `Contracts/Commands/<Feature>/`).
- **Consumers** em `Infrastructure/Consumers/<Feature>/XxxConsumer.cs` (`sealed`, primary constructor) que delegam para a Application via `ISender.Send(...)`; um **`XxxConsumerDefinition`** ao lado configura `UseMessageRetry`, `UseScheduledRedelivery` e bindings.
- Publicação a partir da Application por uma abstração `IMessagingService` implementada com `IBus.Publish` na Infrastructure.
- Idempotência tratada capturando violação de constraint única do Postgres (`PostgresException.ConstraintName`).

## 9. Injeção de dependência

- Um `DependencyInjection.cs` por camada, no namespace `Microsoft.Extensions.DependencyInjection`, com extensões sobre **`IHostApplicationBuilder`**:
  `builder.AddApplicationServices()`, `builder.AddInfrastructureServices()`, `builder.AddWebServices()`.
- Dentro, métodos privados por assunto (`AddPersistence`, `AddMessaging`, `AddRepositoriesServices`, `AddServices`…).

## 10. Configuração

- `appsettings.json` / `.Development.json` / `.Production.json`; variáveis de ambiente no Docker; Azure Key Vault opcional.
- **Options pattern**: classe `sealed XxxOptions` com `public const string SectionName = "Xxx"` e `init`, registrada com `services.Configure<XxxOptions>(configuration.GetSection(XxxOptions.SectionName))`.
- Validação fail-fast de config obrigatória com `Guard.Against.Null` (Ardalis.GuardClauses) / `Throw`.

## 11. Logging e observabilidade

- **Serilog** (`Serilog.AspNetCore`) com `ReadFrom.Configuration` (seção `Serilog` no appsettings), sinks **Console** e **Grafana Loki**, enrichers de ambiente; `UseSerilogRequestLogging()`.
- Logs estruturados com templates (`{Name}`), mensagens de log de negócio em português.
- OpenTelemetry + Prometheus exporter referenciados.

## 12. Clientes HTTP externos e jobs

- **Typed HttpClient**: `services.AddHttpClient<IXxxApiClient, XxxApiClient>((sp, http) => { BaseAddress, Timeout das Options })` + `DelegatingHandler` para autenticação (token em cache). Interface em `Application/Common/Interfaces`, implementação `internal sealed` em `Infrastructure/ExternalServices/<Nome>/`.
- O cliente devolve `Result<T>` (400→Invalid, 404→NotFound, demais falhas→Unavailable), sem lançar exceção para o chamador.
- **Não há Polly/resiliência** no projeto.
- **Jobs periódicos**: `BackgroundService` com `PeriodicTimer`, intervalo vindo de Options, `IServiceScopeFactory` para criar escopo a cada execução e `try/catch` por ciclo. Hospedado dentro da API. (Quartz está referenciado, com um `IJob` `[DisallowConcurrentExecution]`, mas sem `AddQuartz` registrado.)
- Tempo via `TimeProvider` / `IDateTimeProvider`.

## 13. Testes

- **NUnit 3.14** + NUnit3TestAdapter + NUnit.Analyzers, **FluentAssertions 6.12.2**, **Moq 4.20**, coverlet.
- Integração/funcionais: `WebApplicationFactory` (`CustomWebApplicationFactory`), **Testcontainers** (PostgreSql, RabbitMq) e **Respawn** para limpar o banco.
- Projetos: `Domain.UnitTests` (pasta `Entities/`), `Application.UnitTests` (`Features/`, `Common/`), `Application.FunctionalTests`, `Infrastructure.IntegrationTests`.
- Estilo: `[TestFixture]`, `[Test]`, nomes `Metodo_ShouldResultado`, helper `CreateDefault()`.

## 14. Docker

- `Dockerfile.Release` multi-stage (`dotnet/sdk:9.0` → `dotnet/aspnet:9.0`), `USER app`, porta via `ASPNETCORE_URLS`. Há também `Dockerfile.Debug`.
- `docker-compose.yml` por ambiente em `docker/<ambiente>/`, com `.env` + `.env.example`, healthchecks e `depends_on: condition: service_healthy`. Um Postgres compartilhado com **um schema por módulo** e um RabbitMQ compartilhado.

## 15. Versões principais

| Pacote | Versão |
|---|---|
| .NET / SDK | net9.0 / 9.0.100 |
| EF Core / Npgsql EF | 9.0.0 / 9.0.1 |
| EFCore.NamingConventions | 9.0.0 |
| Dapper / Dapper.SqlBuilder | 2.1.72 / 2.0.78 |
| MediatR | 12.4.1 |
| FluentValidation (DI / AspNetCore) | 11.11.0 / 11.3.0 |
| Ardalis.Result (+ AspNetCore, FluentValidation) | 10.1.0 |
| Ardalis.GuardClauses / Throw | 4.6.0 / 1.4.0 |
| AutoMapper | 16.1.1 |
| Scrutor | 6.0.1 |
| MassTransit / MassTransit.RabbitMQ | 8.4.1 |
| Serilog / Serilog.AspNetCore | 4.2.0 / 9.0.0 |
| Swashbuckle / Scalar | 7.1.0 / 2.2.2 |
| Quartz.AspNetCore | 3.13.1 |
| NUnit / FluentAssertions / Moq | 3.14.0 / 6.12.2 / 4.20.72 |
| Testcontainers / Respawn | 4.0.0 / 6.2.1 |

## 16. Convenções de código

- **Nomes de código em inglês**; mensagens de log e comentários em português.
- `Nullable` e `ImplicitUsings` ligados; **`TreatWarningsAsErrors`**.
- File-scoped namespaces, **primary constructors**, `var` liberado, chaves em nova linha (Allman), indentação 4 (2 em xml/json), `end_of_line = lf`.
- `record` para commands, queries, DTOs, mensagens e read models; `class` para entidades, handlers e serviços.
- Handlers, clientes externos e implementações de infra são `internal`/`internal sealed`.
- Pastas compartilhadas com prefixo `_` (`_Shared`, `_Share`).

---

## Decisões novas (o que muda neste projeto e por quê)

| # | Tema | No `viblue_new` | Aqui | Motivo |
|---|---|---|---|---|
| 1 | Vários serviços | Uma solution, um serviço | Uma solution, vários serviços; cada um com as camadas Domain/Application/Infrastructure/Api, prefixo `Promo.` | Arquitetura de serviços do CLAUDE.md |
| 2 | Id | `Guid` + `TenantId` | `long` (BIGSERIAL), **sem tenant** | Modelo de dados do CLAUDE.md; não é multi-tenant |
| 3 | Auditoria | `BaseAuditableEntity` com CreatedBy etc. | Só as colunas de data definidas no modelo (`criado_em`, `criada_em`…) | Modelo de dados do CLAUDE.md; não há usuários |
| 4 | Autenticação | JWT + Keycloak | Nenhuma no MVP (endpoints internos, rede do compose) | Fora do escopo |
| 5 | Schema | `public` + schemas de módulo | Um schema por serviço (`ml`, `publicador`) via `HasDefaultSchema`; `__EFMigrationsHistory` dentro do schema de cada serviço | Cada serviço é dono dos seus dados |
| 6 | Enum no banco | Enum salvo como int/string | `tipo_desconto` como enum nativo do Postgres + array (`MapEnum` no `NpgsqlDataSourceBuilder` + `HasPostgresEnum`) | Exigência do modelo |
| 7 | Mensagens | `BaseMessageRequest<T>` com routing key por tenant | `record OfertaEncontrada` publicado direto com `IPublishEndpoint` (exchange por tipo do MassTransit) | Sem tenant; contrato do CLAUDE.md |
| 8 | Resiliência HTTP | Não existe | `Microsoft.Extensions.Http.Resilience` (`AddStandardResilienceHandler`, baseado em Polly) no cliente do ML | Exigência de retry/backoff e rate limit |
| 9 | Jobs | `BackgroundService` + `PeriodicTimer` | Mesmo padrão (coleta e envio), hospedado no projeto Api de cada serviço | Segue o padrão vigente; Quartz não está em uso real |
| 10 | Licenças | AutoMapper 16 (licença comercial) | **Sem AutoMapper** (mapeamento manual); MediatR fica em 12.4.1, FluentAssertions em 6.x e MassTransit em 8.x (últimas versões open source) | Requisito "tudo open source" |
| 11 | Leituras | Writer + Reader DbContext + Dapper | Só `DbContext` de escrita + Dapper para queries | Volume pequeno; mantém o padrão de queries em Dapper |
| 12 | Logging | Console + Loki + OpenTelemetry | Serilog só Console | Simplicidade local |
| 13 | Idioma dos nomes | Inglês | **Inglês sempre**, inclusive domínio, contrato e banco (ver mapa abaixo) | Decisão do usuário; segue o `viblue_new` |
| 14 | Testes | NUnit | NUnit + FluentAssertions 6 + Moq (mesmo padrão) | — |
| 15 | Documentação da API | Swashbuckle **e** `Microsoft.AspNetCore.OpenApi` + Scalar | Só `Microsoft.AspNetCore.OpenApi` + Scalar (`/scalar/v1`) | O Swashbuckle era redundante |
| 16 | Porta dos containers | `ASPNETCORE_URLS` fixo | Porta padrão da imagem `aspnet:9.0` (8080) | Evita o aviso de override de `HTTP_PORTS` |
| 17 | Evolution API | — | `evoapicloud/evolution-api:v2.3.7`, banco próprio (`evolution`) no mesmo Postgres, sem Redis | Menos containers no ambiente local |

### Estrutura aprovada

```
src/
  Promo.Contracts/                               → mensagens do RabbitMQ
  Promo.Collectors.Core/                         → Domain/ + Application/ comuns aos coletores
  Promo.Collector.MercadoLivre.Infrastructure/   → DbContext (schema ml), cliente ML, MassTransit
  Promo.Collector.MercadoLivre.Api/              → endpoints + job de coleta (BackgroundService)
  Promo.Publisher.WhatsApp.Domain/
  Promo.Publisher.WhatsApp.Application/
  Promo.Publisher.WhatsApp.Infrastructure/       → DbContext (schema publisher), Evolution API, consumers
  Promo.Publisher.WhatsApp.Api/                  → endpoints + job de envio
tests/
  Promo.Collectors.Core.Tests/
  Promo.Collector.MercadoLivre.Tests/
  Promo.Publisher.WhatsApp.Tests/
```

As classes-base (`BaseEntity`, `Error`, `BaseHandler`, `ApiResponse`…) são duplicadas entre coletores e publicador, porque o código compartilhado entre serviços fica restrito a `Promo.Contracts` e `Promo.Collectors.Core`.

### Mapa de nomes (CLAUDE.md → código/banco)

| CLAUDE.md | Código | Banco |
|---|---|---|
| `TipoDesconto` / `tipo_desconto` | `DiscountType` | enum `discount_type` |
| PrecoReduzido, Cupom, Pix, AVista, OfertaRelampago, OfertaDoDia, EventoSazonal, LeveMaisPagueMenos, Cashback, PrimeiraCompra | PriceReduced, Coupon, Pix, CashPayment, FlashSale, DealOfTheDay, SeasonalEvent, BuyMoreSaveMore, Cashback, FirstPurchase | `price_reduced`, `coupon`, `pix`, `cash_payment`, `flash_sale`, `deal_of_the_day`, `seasonal_event`, `buy_more_save_more`, `cashback`, `first_purchase` |
| `OfertaEncontrada` | `PromotionFound` | — |
| schema `ml` / `publicador` | — | `ml` / `publisher` |
| `produtos` / `historico_precos` / `promocoes` | `Product` / `PriceSnapshot` / `Promotion` | `products` / `price_history` / `promotions` |
| `candidatas` / `envios` | `Candidate` / `Delivery` | `candidates` / `deliveries` |
| status `aguardando_link` / `enviada` / `expirada` | `PromotionStatus.AwaitingLink / Sent / Expired` | `awaiting_link` / `sent` / `expired` |
| Coletor / Publicador | Collector / Publisher | — |
| `id_externo`, `nome`, `imagem_url`, `categoria`, `criado_em` | `ExternalId`, `Name`, `ImageUrl`, `Category`, `CreatedAt` | `external_id`, `name`, `image_url`, `category`, `created_at` |
| `preco`, `preco_pix`, `preco_original`, `coletado_em` | `Price`, `PixPrice`, `OriginalPrice`, `CollectedAt` | `price`, `pix_price`, `original_price`, `collected_at` |
| `valor_original`, `valor_final`, `valor_pix`, `desconto_pct` | `OriginalValue`, `FinalValue`, `PixValue`, `DiscountPct` | `original_value`, `final_value`, `pix_value`, `discount_pct` |
| `tipos_desconto`, `cupom_codigo`, `evento`, `parcelas_sem_juros` | `DiscountTypes`, `CouponCode`, `EventName`, `InterestFreeInstallments` | `discount_types`, `coupon_code`, `event_name`, `interest_free_installments` |
| `link_afiliado`, `mensagem`, `criada_em`, `expira_em` | `AffiliateLink`, `Message`, `CreatedAt`, `ExpiresAt` | `affiliate_link`, `message`, `created_at`, `expires_at` |
| `loja`, `oferta_id`, `recebida_em` | `Store`, `PromotionId`, `ReceivedAt` | `store`, `promotion_id`, `received_at` |
| `canal`, `enviada_em`, `mensagem_id`, `erro` | `Channel`, `SentAt`, `MessageId`, `Error` | `channel`, `sent_at`, `message_id`, `error` |

### Decisões do Passo 3 (banco)

- **`ProductExternalId` no evento e em `publisher.candidates`**: a regra "não enviar o mesmo produto em 24 h" precisa identificar o produto, e cada coleta gera uma promoção (e um `PromotionId`) nova. O contrato `PromotionFound` ganhou `ProductExternalId` (ex.: `MLB123456789`), e `candidates` ganhou `product_external_id` (indexado com `store`).
- **Enum `discount_type` no schema do coletor** (`ml.discount_type`): cada coletor é dono do seu tipo. Mapeado nos dois níveis: `NpgsqlDataSourceBuilder.MapEnum` (ADO/Dapper) e `UseNpgsql(o => o.MapEnum)` (EF/migrations). Rótulos em snake_case pelo tradutor padrão do Npgsql.
- **`status` como `varchar(20)`** com `ValueConverter` (`awaiting_link`/`sent`/`expired`) e default no banco. O sentinel do EF é um valor inexistente, então o EF sempre envia o status, e o default só cobre inserts manuais.
- **`price_history` não herda `BaseEntity`**: a chave é composta `(product_id, collected_at)`, sem `id`.
- **Sem propriedades de navegação**: FKs configuradas com `HasOne<T>().WithMany()`, com `ON DELETE CASCADE`.
- **CHECK `original_value > 0`** em `ml.promotions`, para a coluna calculada `discount_pct` nunca dividir por zero.
- **Migrations**: `dotnet-ef` 9.0.0 como ferramenta local (`.config/dotnet-tools.json`) e `IDesignTimeDbContextFactory` na Infrastructure, para gerar migrations sem subir o host (que exige RabbitMQ). Toda a configuração do Npgsql/EF fica em `DbContextSetup`, usada pela DI, pela factory e pelos testes.
- **Testes de integração** de banco com Testcontainers (Postgres 17) em `tests/*/Infrastructure/Data`, marcados com `[Category("Integration")]`.

### Decisões do Passo 4 (regras dos coletores)

Código em `Promo.Collectors.Core/Domain/Promotions/{Detection,Messages}`: funções puras, sem I/O, testadas em `Promo.Collectors.Core.Tests`. Os coletores chamam um único ponto, `PromotionEvaluator.Evaluate(...)`, que executa filtro → detecção → dedup → mensagem → `Promotion.Create`.

- **Mediana ponderada pelo tempo.** Como o histórico só grava mudanças de preço, cada preço vale do seu `collected_at` até o próximo snapshot (ou até agora). A mediana de 30 dias e o mínimo de 90 dias consideram quanto tempo cada preço durou, não quantos snapshots existem. O snapshot imediatamente anterior à janela conta a partir do início dela, então o repositório (Passo 5) deve trazer os snapshots dos últimos 90 dias **mais o último anterior a esse período**.
- **Snapshots com `collected_at >= agora` são ignorados** na detecção, então é seguro gravar o histórico antes de detectar.
- **Regra 2 (menor preço de 90 dias)** usa "estritamente menor": preço igual ao mínimo não conta, senão um preço estável viraria oferta todo dia. Ela também exige um desconto mínimo sobre a mediana, `MinDiscountPctForLowestRule` (padrão 5%; 0 desliga), para quedas de 1% não virarem oferta. `IsLowestInWindow` continua sendo um fato: a linha "📉 Menor preço" e o bônus do score valem sempre que a oferta é criada por qualquer regra. As regras 1 e 2 só valem com histórico suficiente (≥ 7 dias); sem ele, só a regra 3.
- **Regra 3** compara o preço **efetivo** (com PIX e cupom) com o "de" da loja.
- **Valor de referência (`original_value`)**: a mediana de 30 dias quando há histórico; o "de" da loja só quando não há.
- **Cupom**: valor fixo ou percentual, aplicado ao preço do cartão e ao do PIX; o preço nunca fica abaixo de R$ 0,01.
- **Tipos de desconto**: `PriceReduced` quando o preço do cartão está abaixo da referência; `Pix` (ou `CashPayment`, se o coletor identificou "à vista") quando há preço PIX menor; `Coupon`; `SeasonalEvent` quando há nome de evento; e os tipos informados pelo coletor (relâmpago, oferta do dia, cashback...).
- **Mensagem**: o cabeçalho mostra o menor preço efetivo e o % **sempre arredondado para inteiro** (decisão do usuário; o banco guarda 2 casas). As parcelas usam o preço do cartão. O nome é limpo de `* _ ~ \`` e cortado em palavra inteira (≤ 80 caracteres, com "…"). Dinheiro sai em `R$ 1.234,56` com `NumberFormatInfo` próprio, sem depender da cultura do servidor.
- **Link de afiliado**: a mensagem é criada sem a linha do link; o PATCH (Passo 5) usa `PromotionMessageFormatter.AppendAffiliateLink`, que produz o mesmo texto que formatar com o link (há teste garantindo isso). Assim não é preciso guardar o preço do cartão na tabela.
- **Configuração** (`Collection` no appsettings → `CollectionOptions`): `IntervalMinutes`, `DefaultEmoji`, `Detection` (limites), `Score` (pesos), `Filters` (preço mínimo e palavras bloqueadas) e `Categories[]` (nome, termos de busca, `Enabled` e overrides de intervalo, emoji, preço mínimo e palavras bloqueadas extras). `RulesFor(categoria)` monta as regras efetivas. Listas no código começam vazias, porque o binder do .NET acrescentaria os valores da configuração aos defaults; os valores padrão ficam no appsettings.

### Decisões do Passo 5 (coletor do Mercado Livre)

- **Fluxo comum no Core, acesso à loja no coletor.** `CollectCategoryCommand`, `PromotionSetAffiliateLinkCommand`, `PromotionsExpireCommand` e `PromotionGetWithPaginationQuery` ficam em `Promo.Collectors.Core`; cada coletor implementa só `IStoreClient` (busca → `StoreListing`) e os repositórios. Amazon e Shopee reaproveitam tudo.
- **SQL do Core sem schema**: o `NpgsqlDataSource` de cada coletor define `SearchPath` = schema do coletor (`ml`), então as queries Dapper compartilhadas resolvem para o schema certo.
- **Dapper + `timestamptz`**: um `TypeHandler` converte o `DateTime` UTC do Npgsql em `DateTimeOffset`.
- **API do Mercado Livre (verificado em 09/12/2026)**: sem token, **todos** os endpoints devolvem 403 (`PolicyAgent`), inclusive os que antes eram públicos. Há relatos de 403 em `/sites/MLB/search` e em `/items/{id}` de outros vendedores mesmo com token; o catálogo (`/products/search`) aparece como o caminho que funciona. A documentação oficial não pôde ser lida automaticamente (o portal bloqueia acesso automatizado). Por isso o cliente usa o **catálogo**: `products/search` → `products/{id}` (buy box: `price`, `original_price`) → fallback `products/{id}/items?limit=1`. A leitura do JSON é tolerante (campo ausente vira null, produto sem preço é ignorado). **Pendente: validar com credenciais reais.**
- **OAuth**: fluxo *authorization code* (`/auth/mercadolivre/login` → `callback?code=` ou `POST /auth/mercadolivre/code`). Tokens ficam em `ml.oauth_tokens` (uma linha), porque o refresh token só pode ser usado uma vez e cada renovação devolve um novo. A renovação é serializada por `SemaphoreSlim` num serviço singleton, com margem de 10 min antes de expirar. Em 401, o handler força uma renovação e repete a chamada uma vez. Sem token, o cliente nem chama a API.
- **Resiliência**: `Microsoft.Extensions.Http.Resilience` (`AddStandardResilienceHandler`), com 4 retries exponenciais com jitter, respeitando `Retry-After` em 429, além de circuit breaker e timeouts, e uma pausa configurável entre chamadas. O handler de resiliência é o externo, então cada retry passa de novo pela autorização. O endpoint de token **não** tem retry automático, para não queimar um refresh token.
- **Job**: `CollectionWorker` (BackgroundService + `PeriodicTimer` de 1 min, no padrão do `viblue_new`). A cada tick, expira promoções vencidas e roda as categorias cujo intervalo venceu, uma por vez. `Collection:Enabled` liga/desliga o job; `POST /collections/{categoria}/run` roda na hora.
- **Ordem no PATCH do link**: publica `PromotionFound` **antes** do commit. Se o commit falhar, o usuário repete e o publicador é idempotente por (loja, promoção); a ordem inversa poderia perder o evento.
- **Endpoints**: `GET /promotions?status=awaiting_link&category=`, `PATCH /promotions/{id}/affiliate-link`, `GET /collections/categories`, `POST /collections/{categoria}/run`, `GET /auth/mercadolivre/{login,callback,status}`, `POST /auth/mercadolivre/code`.

### Decisões do Passo 6 (publicador de WhatsApp)

- **Consumer idempotente** (`PromotionFoundConsumer`): `CandidateRegisterCommand` primeiro procura (loja, promoção); se duas entregas concorrentes passarem pela checagem, a violação do índice único `ux_candidates_store_promotion_id` é tratada como sucesso. Evento inválido é logado e descartado (retry não resolveria); outros erros têm retry exponencial do MassTransit (5 tentativas). O consumer é registrado explicitamente (`AddConsumer<,>`), porque a varredura por assembly ignora classes `internal`.
- **A fila `promotion-found` nasce quando o publicador sobe pela primeira vez.** Eventos publicados antes disso não têm fila para chegar e se perdem (comportamento normal do RabbitMQ com fanout).
- **Seleção** (`CandidateRepository.GetNextToSendAsync`): maior score (empate: a mais antiga), não expirada, ainda não enviada, com menos de `MaxAttemptsPerCandidate` falhas, e cujo produto (loja + id externo) não teve envio com sucesso nas últimas `ProductCooldownHours` horas, mesmo que por outra promoção.
- **Horário de silêncio e teto diário** (`PublishingSchedule`, no Domain): avaliados no fuso `Publisher:TimeZone` (America/Sao_Paulo); a faixa pode cruzar a meia-noite (23h–7h); início igual ao fim desliga. O teto conta só envios com sucesso do dia local.
- **WhatsApp desconectado não gasta tentativa**: antes de enviar, o handler consulta `connectionState`; com a sessão fechada a Evolution segura o envio até o timeout (verificado no container), então o envio é só adiado.
- **Sem retry HTTP automático na Evolution API**: um envio que deu timeout pode ter chegado ao grupo e o retry o duplicaria. As falhas ficam em `deliveries` e o job tenta de novo no próximo ciclo, até `MaxAttemptsPerCandidate`.
- **Job** (`PublishingWorker`): tick de 1 min; envia quando passou `IntervalMinutes` + 0..`RandomDelaySeconds` s desde a última tentativa (lida do banco ao reiniciar). Silêncio, teto, fila vazia e WhatsApp desconectado não contam como tentativa, então a próxima oferta sai assim que possível.
- **Sem imagem**: envia `sendText` em vez de `sendMedia`.
- **Instantes sempre em UTC** no domínio (`ToUniversalTime()`): o Npgsql só grava `timestamptz` com offset 0, e eventos de outros serviços podem chegar com qualquer offset.
- **Health**: `/health` fica `Degraded` (HTTP 200) com o WhatsApp desconectado, para não derrubar o container por isso; `/health/whatsapp` devolve 503 com o estado da sessão até ela estar aberta.
- **Endpoints**: `GET /candidates?pendingOnly=`, `GET /deliveries?succeeded=`, `POST /publishing/send-next?ignoreSchedule=`, `GET /whatsapp/status`, `POST /whatsapp/connect`, `GET /whatsapp/qrcode` (PNG), `GET /whatsapp/groups`.
- **Formatos da Evolution API** conferidos no container `v2.3.7` em 09/12/2026 (create, connectionState, connect/QR, fetchAllGroups, erros 401/404/500). A resposta de envio com sucesso (`key.id`) segue a documentação, porque precisa de um número conectado para conferir.
