using eShopLegacyMVC.Controllers;
using eShopLegacyMVC.Identity;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddControllersWithViews()
                .AddApplicationPart(typeof(HealthController).Assembly);
builder.Services.AddLegacyIdentity(builder.Configuration);

var app = builder.Build();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Health}/{action=Get}/{id?}");
app.MapControllers();
app.MapGet("/", () => Results.Redirect("/health", permanent: false));

app.Run();

public partial class Program;
