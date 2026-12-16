using eShopLegacyMVC.Controllers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddControllers()
                .AddApplicationPart(typeof(HealthController).Assembly);

var app = builder.Build();

app.MapControllers();
app.MapGet("/", () => Results.Redirect("/health", permanent: false));

app.Run();

public partial class Program;
