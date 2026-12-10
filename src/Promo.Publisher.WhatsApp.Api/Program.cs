using Promo.Publisher.WhatsApp.Infrastructure.Data;
using Promo.Publisher.WhatsApp.Infrastructure.Extensions;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.AddApplicationServices();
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

app.AddScalarConfigured();

app.MapHealthChecks("/health");
app.MapEndpoints();

app.Run();

public partial class Program { }
