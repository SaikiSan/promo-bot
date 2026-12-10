using Promo.Collector.MercadoLivre.Infrastructure.Data;
using Promo.Collector.MercadoLivre.Infrastructure.Extensions;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.AddCollectorsCoreServices();
builder.AddInfrastructureServices();
builder.AddWebServices();
builder.AddSerilogConfiguration();
builder.AddScalar();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.InitializeDatabaseAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseSerilogRequestLogging();

app.UsePrivateNetworkAccess();
app.UseCors();

app.AddScalarConfigured();

app.MapHealthChecks("/health");
app.MapEndpoints();

app.Run();

public partial class Program { }
