using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using eShopLegacy.Catalog.Seeding;
using eShopLegacy.Common.Messaging;
using eShopLegacy.Common.Storage;
using eShopLegacy.Utilities;
using eShopLegacyMVC.Catalog;
using eShopLegacyMVC.Controllers;
using eShopLegacyMVC.Diagnostics;
using eShopLegacyMVC.Identity;
using eShopLegacyMVC.Session;
using eShopLegacyMVC.Storage;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.Logging;

#nullable enable

const string HostTestsExceptionHeader = "x-eshop-hosttests-request-id";

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonConsole(options => options.IncludeScopes = true);

builder.Services.AddHealthChecks();

builder.Services.AddLocalization();

builder.Services.AddControllersWithViews(options =>
                {
                    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
                })
                .AddApplicationPart(typeof(HealthController).Assembly)
                .AddViewLocalization()
                .AddDataAnnotationsLocalization()
                .AddJsonOptions(options =>
                {
                    options.JsonSerializerOptions.PropertyNamingPolicy = null;
                    options.JsonSerializerOptions.DictionaryKeyPolicy = null;
                });

builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = ".eShopLegacy.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.SuppressXFrameOptionsHeader = false;
});

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var culture = new CultureInfo("en-US");
    options.DefaultRequestCulture = new RequestCulture(culture);
    options.SupportedCultures = new[] { culture };
    options.SupportedUICultures = options.SupportedCultures;
});

builder.Services.AddLegacyIdentity(builder.Configuration);
ConfigureStorageModule(builder);
ConfigureCatalogModule(builder);
ConfigureSessionModule(builder);
ConfigureDataProtection(builder);

var app = builder.Build();

var localizationOptions = app.Services.GetRequiredService<IOptions<RequestLocalizationOptions>>().Value;

app.Use(async (context, next) =>
{
    var activity = Activity.Current;
    Activity? started = null;
    if (activity is null)
    {
        started = new Activity("eShopLegacyMVC.Request");
        started.Start();
        activity = started;
    }

    var rawUserAgent = context.Request.Headers.UserAgent.ToString();
    var userAgent = string.IsNullOrWhiteSpace(rawUserAgent)
        ? "unknown-user-agent"
        : WebHelper.ResolveUserAgent(rawUserAgent) ?? "unknown-user-agent";
    var loggerFactory = context.RequestServices.GetRequiredService<ILoggerFactory>();
    var logger = loggerFactory.CreateLogger("RequestContext");
    using (logger.BeginScope(new Dictionary<string, object?>
    {
        ["ActivityId"] = activity?.Id ?? context.TraceIdentifier,
        ["RequestInfo"] = $"{context.Request.Method} {context.Request.Path}{context.Request.QueryString}, {userAgent}"
    }))
    {
        var start = Stopwatch.GetTimestamp();
        try
        {
            await next().ConfigureAwait(false);
            logger.LogInformation("HTTP {Method} {Path} completed with {StatusCode} in {ElapsedMilliseconds}ms.",
                context.Request.Method, context.Request.Path, context.Response.StatusCode,
                Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        finally
        {
            started?.Stop();
        }
    }
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
}

var exceptionRecorder = app.Services.GetService<IRequestExceptionRecorder>();
if (exceptionRecorder is not null)
{
    app.Use(async (context, next) =>
    {
        await next().ConfigureAwait(false);

        if (!context.Request.Headers.TryGetValue(HostTestsExceptionHeader, out StringValues requestId) ||
            StringValues.IsNullOrEmpty(requestId))
        {
            return;
        }

        var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();
        if (exceptionFeature?.Error is Exception error)
        {
            exceptionRecorder.Record(requestId.ToString(), error);
        }
    });
}

app.UseHttpsRedirection();

app.UseStaticFiles();
app.UseRequestLocalization(localizationOptions);
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();
app.UseSession();
app.UseWhen(context => !context.Request.Path.Equals("/error", StringComparison.OrdinalIgnoreCase),
    branch => branch.UseSessionMetadataInitialization());

app.MapAreaControllerRoute(
    name: "admin",
    areaName: "Admin",
    pattern: "admin/{controller=Home}/{action=Index}/{id?}");
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Catalog}/{action=Index}/{id?}");
app.MapControllers();
app.MapGet("/", () => Results.Redirect("/catalog", permanent: false));

app.Run();

static void ConfigureCatalogModule(WebApplicationBuilder builder)
{
    var catalogSection = builder.Configuration.GetSection("Catalog");
    var useMockData = catalogSection.GetValue("UseMockData", false);
    var useCustomizationData = catalogSection.GetValue("UseCustomizationData", false);
    var catalogConnectionString = catalogSection.GetValue<string?>("ConnectionString")
        ?? builder.Configuration.GetConnectionString("CatalogDBContext");

    builder.Services.AddCatalogModule(options =>
    {
        options.UseMockData = useMockData;
        options.UseCustomizationData = useCustomizationData;

        if (useMockData)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(catalogConnectionString))
        {
            throw new InvalidOperationException("Catalog connection string is required when mock data is disabled.");
        }

        var commandTimeoutSeconds = catalogSection.GetValue<int?>("Initialization:CommandTimeoutSeconds");
        options.UseSqlServer(catalogConnectionString, sql =>
        {
            sql.EnableRetryOnFailure();
            sql.UseCompatibilityLevel(150);
            if (commandTimeoutSeconds.HasValue && commandTimeoutSeconds.Value > 0)
            {
                sql.CommandTimeout(commandTimeoutSeconds.Value);
            }
        });

        options.ConfigureSeed(seed => seed.UseCustomizationData = useCustomizationData);
        options.ConfigureInitialization(initialization =>
        {
            initialization.UseMockData = useMockData;
            var lockTimeoutSeconds = catalogSection.GetValue<int?>("Initialization:LockTimeoutSeconds");
            if (lockTimeoutSeconds.HasValue && lockTimeoutSeconds.Value > 0)
            {
                initialization.LockTimeout = TimeSpan.FromSeconds(lockTimeoutSeconds.Value);
            }

            if (commandTimeoutSeconds.HasValue && commandTimeoutSeconds.Value > 0)
            {
                initialization.CommandTimeout = TimeSpan.FromSeconds(commandTimeoutSeconds.Value);
            }

            var lockResource = catalogSection.GetValue<string?>("Initialization:ApplicationLockResource");
            if (!string.IsNullOrWhiteSpace(lockResource))
            {
                initialization.ApplicationLockResource = lockResource;
            }
        });

        options.UsePictureSink(provider =>
        {
            var storage = provider.GetRequiredService<IPictureStorage>();
            return new BlobCatalogPictureSink(storage);
        });

        var queueSection = catalogSection.GetSection("Queue");
        var queueConnectionString = queueSection.GetValue<string?>("ConnectionString");
        var queueName = queueSection.GetValue<string?>("QueueName");
        var queueSubject = queueSection.GetValue<string?>("Subject");

        if (string.IsNullOrWhiteSpace(queueConnectionString) || string.IsNullOrWhiteSpace(queueName))
        {
            throw new InvalidOperationException("Catalog queue settings must include both connection string and queue name.");
        }

        options.ConfigureQueue(queue =>
        {
            queue.ConnectionString = queueConnectionString;
            queue.QueueName = queueName;
            if (!string.IsNullOrWhiteSpace(queueSubject))
            {
                queue.Subject = queueSubject;
            }
        });
    });
}

static void ConfigureStorageModule(WebApplicationBuilder builder)
{
    builder.Services.AddStorageModule(builder.Configuration);
}

static void ConfigureSessionModule(WebApplicationBuilder builder)
{
    var sessionSection = builder.Configuration.GetSection("Session");
    var cacheSection = sessionSection.GetSection("Cache");
    var cookieSection = sessionSection.GetSection("Cookie");

    var connectionString = cacheSection.GetValue<string?>("ConnectionString");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException("Session cache connection string is required.");
    }

    builder.Services.AddSqlServerSessionModule(options =>
    {
        options.Cache.ConnectionString = connectionString;
        options.Cache.SchemaName = cacheSection.GetValue("SchemaName", "dbo");
        options.Cache.TableName = cacheSection.GetValue("TableName", "CacheData");

        var cleanupSeconds = cacheSection.GetValue<int?>("ExpiredItemsDeletionIntervalSeconds");
        if (cleanupSeconds.HasValue && cleanupSeconds.Value > 0)
        {
            options.Cache.ExpiredItemsDeletionInterval = TimeSpan.FromSeconds(cleanupSeconds.Value);
        }

        var cookieName = cookieSection.GetValue<string?>("Name") ?? sessionSection.GetValue<string?>("CookieName");
        options.CookieName = string.IsNullOrWhiteSpace(cookieName) ? ".eShopLegacy.Session" : cookieName;

        options.CookieHttpOnly = cookieSection.GetValue("HttpOnly", sessionSection.GetValue("CookieHttpOnly", true));

        var securePolicy = cookieSection.GetValue<string?>("SecurePolicy") ?? sessionSection.GetValue<string?>("CookieSecurePolicy");
        if (!string.IsNullOrWhiteSpace(securePolicy) &&
            Enum.TryParse<CookieSecurePolicy>(securePolicy, ignoreCase: true, out var parsedPolicy))
        {
            options.CookieSecurePolicy = parsedPolicy;
        }

        var sameSite = cookieSection.GetValue<string?>("SameSite") ?? sessionSection.GetValue<string?>("CookieSameSite");
        if (!string.IsNullOrWhiteSpace(sameSite) &&
            Enum.TryParse<SameSiteMode>(sameSite, ignoreCase: true, out var parsedSameSite))
        {
            options.SameSite = parsedSameSite;
        }

        var idleMinutes = sessionSection.GetValue("IdleTimeoutMinutes", 20);
        options.IdleTimeout = TimeSpan.FromMinutes(Math.Max(1, idleMinutes));
    });
}

static void ConfigureDataProtection(WebApplicationBuilder builder)
{
    var dataProtectionSection = builder.Configuration.GetSection("DataProtection");
    var applicationName = dataProtectionSection.GetValue<string?>("ApplicationName")
        ?? dataProtectionSection.GetValue<string?>("ApplicationDiscriminator")
        ?? builder.Environment.ApplicationName;

    var protectionBuilder = builder.Services.AddDataProtection()
        .SetApplicationName(applicationName);

    var keyLifetimeDays = dataProtectionSection.GetValue<int?>("KeyLifetimeDays");
    if (keyLifetimeDays.HasValue && keyLifetimeDays.Value > 0)
    {
        protectionBuilder.SetDefaultKeyLifetime(TimeSpan.FromDays(keyLifetimeDays.Value));
    }

    var keyDirectory = ResolveKeyDirectory(builder.Environment, dataProtectionSection);
    Directory.CreateDirectory(keyDirectory);
    protectionBuilder.PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));

    ConfigureKeyEncryption(builder.Environment, dataProtectionSection, protectionBuilder);
}

static string ResolveKeyDirectory(IHostEnvironment environment, IConfigurationSection dataProtectionSection)
{
    var configuredPath = dataProtectionSection.GetValue<string?>("KeyDirectory");
    if (string.IsNullOrWhiteSpace(configuredPath))
    {
        if (environment.IsDevelopment())
        {
            return Path.Combine(environment.ContentRootPath, "App_Data", "DataProtection-Keys");
        }

        throw new InvalidOperationException("DataProtection:KeyDirectory must be configured to an absolute durable path outside the application layout.");
    }

    var expandedPath = Environment.ExpandEnvironmentVariables(configuredPath);
    var isAbsolute = Path.IsPathRooted(expandedPath);
    var resolvedPath = isAbsolute
        ? expandedPath
        : Path.GetFullPath(expandedPath, environment.ContentRootPath);

    var allowsRelative = environment.IsDevelopment() || environment.IsEnvironment("Testing");
    if (!allowsRelative && !isAbsolute)
    {
        throw new InvalidOperationException("DataProtection:KeyDirectory must be an absolute path when running outside Development.");
    }

    return resolvedPath;
}

static void ConfigureKeyEncryption(IHostEnvironment environment, IConfigurationSection dataProtectionSection, IDataProtectionBuilder protectionBuilder)
{
    var encryptionSection = dataProtectionSection.GetSection("KeyEncryption");
    var isRelaxedEnvironment = environment.IsDevelopment() || environment.IsEnvironment("Testing");
    if (TryConfigureCertificateEncryption(encryptionSection, protectionBuilder))
    {
        return;
    }

    if (isRelaxedEnvironment)
    {
        if (OperatingSystem.IsWindows() && encryptionSection.GetValue("UseWindowsDpapi", false))
        {
            protectionBuilder.ProtectKeysWithDpapiNG();
        }

        return;
    }

    if (!isRelaxedEnvironment)
    {
        throw new InvalidOperationException("Configure DataProtection:KeyEncryption with a certificate path or thumbprint for non-development environments.");
    }
}

static bool TryConfigureCertificateEncryption(IConfigurationSection encryptionSection, IDataProtectionBuilder protectionBuilder)
{
    var certificate = LoadKeyCertificate(encryptionSection);
    if (certificate is null)
    {
        return false;
    }

    protectionBuilder.ProtectKeysWithCertificate(certificate);
    var decryptionCertificates = new List<X509Certificate2> { certificate };
    foreach (var previousSection in encryptionSection.GetSection("DecryptionCertificates").GetChildren())
    {
        var previous = LoadKeyCertificate(previousSection)
            ?? throw new InvalidOperationException("Each data-protection decryption certificate must specify a path or thumbprint.");
        decryptionCertificates.Add(previous);
    }

    protectionBuilder.UnprotectKeysWithAnyCertificate(decryptionCertificates.ToArray());
    return true;
}

static X509Certificate2? LoadKeyCertificate(IConfigurationSection encryptionSection)
{
    var certificatePath = encryptionSection.GetValue<string?>("CertificatePath");
    if (!string.IsNullOrWhiteSpace(certificatePath))
    {
        var expandedPath = Environment.ExpandEnvironmentVariables(certificatePath);
        var resolvedPath = Path.GetFullPath(expandedPath);
        if (!File.Exists(resolvedPath))
        {
            throw new FileNotFoundException("DataProtection:KeyEncryption certificate file was not found.", resolvedPath);
        }

        var certificatePassword = encryptionSection.GetValue<string?>("CertificatePassword");
        var certificate = X509CertificateLoader.LoadPkcs12FromFile(
            resolvedPath, certificatePassword, X509KeyStorageFlags.EphemeralKeySet);

        if (!certificate.HasPrivateKey)
        {
            throw new InvalidOperationException("The data-protection certificate must include its private key.");
        }

        return certificate;
    }

    var thumbprint = encryptionSection.GetValue<string?>("CertificateThumbprint");
    if (!string.IsNullOrWhiteSpace(thumbprint))
    {
        var storeName = encryptionSection.GetValue("StoreName", StoreName.My);
        var storeLocation = encryptionSection.GetValue("StoreLocation", StoreLocation.LocalMachine);
        using var store = new X509Store(storeName, storeLocation);
        store.Open(OpenFlags.ReadOnly);
        var certificates = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false);
        if (certificates.Count == 0)
        {
            throw new InvalidOperationException($"No certificate with thumbprint '{thumbprint}' was found in {storeLocation}/{storeName}.");
        }

        if (!certificates[0].HasPrivateKey)
        {
            throw new InvalidOperationException("The data-protection certificate must include its private key.");
        }

        return certificates[0];
    }

    return null;
}

public partial class Program;
