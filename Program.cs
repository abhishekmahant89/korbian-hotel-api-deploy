using System.Net.NetworkInformation;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using MyApi.Hubs;
using MyApi.Models;
using MyApi.Services;
using MyApi.Services.Payments;
using PosLicenseServer.Data;
using PosLicenseServer.Models;
using Serilog;

Environment.CurrentDirectory = AppContext.BaseDirectory;

// Ensure ProgramData standard directories exist
string programDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "RestaurantPOS");
string configDir = Path.Combine(programDataDir, "Config");
string dataDir = Path.Combine(programDataDir, "Data");
string logsDir = Path.Combine(programDataDir, "Logs");
Directory.CreateDirectory(configDir);
Directory.CreateDirectory(dataDir);
Directory.CreateDirectory(logsDir);

// Configure Serilog Logging
var logFilePath = Path.Combine(logsDir, "api-.log");
var loggerConfig = new LoggerConfiguration()
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File(logFilePath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}");

if (OperatingSystem.IsWindows())
{
    try
    {
        loggerConfig.WriteTo.EventLog("RestaurantPOSApi", manageEventSource: false);
    }
    catch { }
}

Log.Logger = loggerConfig.CreateLogger();

// Single Instance Mutex Check (Requirement 10)
if (OperatingSystem.IsWindows() && !args.Contains("--ignore-instance-check"))
{
    try
    {
        const string MutexName = @"Global\RestaurantPOSApi_Mutex";
        using var singleInstanceMutex = new Mutex(true, MutexName, out bool isOnlyInstance);
        if (!isOnlyInstance)
        {
            Log.Warning("Another instance of RestaurantPOSApi is already running. Exiting new instance.");
            Console.WriteLine("[ERROR] RestaurantPOSApi is already running on this machine.");
            return;
        }
    }
    catch (UnauthorizedAccessException)
    {
        Log.Warning("Another instance of RestaurantPOSApi is running as a privileged service.");
    }
}

try
{
    Log.Information("Initializing RestaurantPOSApi Host...");

    var builder = WebApplication.CreateBuilder(args);

    // Support Windows Service hosting (Requirement 4)
    builder.Host.UseWindowsService(options =>
    {
        options.ServiceName = "RestaurantPOSApi";
    });
    builder.Host.UseSerilog();

    // Additional configuration sources: %ProgramData%\RestaurantPOS\Config\appsettings.json
    string externalConfigPath = Path.Combine(configDir, "appsettings.json");
    builder.Configuration.AddJsonFile(externalConfigPath, optional: true, reloadOnChange: true);

    // Port and Host configuration (default: 0.0.0.0:8080 or cloud PORT env var)
    int targetPort = 8080;
    if (int.TryParse(Environment.GetEnvironmentVariable("PORT"), out int envPort) && envPort > 0)
    {
        targetPort = envPort;
    }
    else if (int.TryParse(builder.Configuration["ApiSettings:Port"], out int configuredPort) && configuredPort > 0)
    {
        targetPort = configuredPort;
    }

    string bindingHost = builder.Configuration["ApiSettings:Host"] ?? "0.0.0.0";
    string listenUrl = $"http://{bindingHost}:{targetPort}";

    // Check for Port Conflicts (Requirement 11)
    try
    {
        var activeListeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
        bool portInUse = activeListeners.Any(endpoint => endpoint.Port == targetPort);
        if (portInUse)
        {
            var conflictMsg = $"Port {targetPort} is already in use by another process. Please stop the conflicting process or change ApiSettings:Port in {externalConfigPath}.";
            Log.Error(conflictMsg);
            throw new InvalidOperationException(conflictMsg);
        }
    }
    catch (InvalidOperationException) { throw; }
    catch (Exception ex)
    {
        Log.Warning(ex, "Could not check TCP port availability.");
    }

    builder.WebHost.UseUrls(listenUrl);

    // Database Provider Selection: SQLite (default local) or PostgreSQL (cloud / Render DATABASE_URL)
    string? envDbUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
    string dbProvider = builder.Configuration["DatabaseProvider"] ?? (!string.IsNullOrWhiteSpace(envDbUrl) ? "Postgres" : "Sqlite");
    string? connStr = builder.Configuration.GetConnectionString("DefaultConnection");
    if (!string.IsNullOrWhiteSpace(envDbUrl) && (string.IsNullOrWhiteSpace(connStr) || connStr.Contains("localhost", StringComparison.OrdinalIgnoreCase)))
    {
        connStr = envDbUrl;
        dbProvider = "Postgres";
    }

    // Automatically parse PostgreSQL URI format (e.g. postgresql://user:pass@host/db) into standard Npgsql format
    if (!string.IsNullOrWhiteSpace(connStr) && (connStr.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) || connStr.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)))
    {
        try
        {
            var uri = new Uri(connStr);
            var userInfo = uri.UserInfo.Split(':');
            var csBuilder = new NpgsqlConnectionStringBuilder
            {
                Host = uri.Host,
                Port = uri.Port > 0 ? uri.Port : 5432,
                Database = uri.AbsolutePath.TrimStart('/'),
                Username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "",
                Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "",
                SslMode = SslMode.Prefer
            };
            connStr = csBuilder.ConnectionString;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to parse PostgreSQL URI, passing raw connection string.");
        }
    }

    string sqliteDbPath = Path.Combine(dataDir, "restaurantpos.db");

    bool useSqlite = dbProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(connStr);

    if (useSqlite)
    {
        builder.Services.AddDbContext<PosDbContext>(options =>
            options.UseSqlite($"Data Source={sqliteDbPath};Cache=Shared"));
        Log.Information("Configured SQLite Database: {Path}", sqliteDbPath);
    }
    else
    {
        builder.Services.AddDbContext<PosDbContext>(options =>
            options.UseNpgsql(connStr));
        try
        {
            var safe = new NpgsqlConnectionStringBuilder(connStr);
            Log.Information("Configured PostgreSQL Database: Host={Host};Port={Port};Database={Database}", safe.Host, safe.Port, safe.Database);
        }
        catch
        {
            Log.Information("Configured PostgreSQL Database.");
        }
    }

    builder.Services.AddHttpClient();
    builder.Services.AddSignalR();
    builder.Services.AddScoped<IPaymentProvider, PaytmPaymentProvider>();
    builder.Services.AddScoped<PaymentService>();

    // License Server Service
    string licenseDbPath = Path.Combine(dataDir, "licenses.db");
    if (!File.Exists(licenseDbPath) && File.Exists("licenses.db"))
    {
        try { File.Copy("licenses.db", licenseDbPath, true); } catch { }
    }
    string effectiveLicDbPath = File.Exists(licenseDbPath) ? licenseDbPath : "licenses.db";
    builder.Services.AddSingleton<LicenseDb>(sp => new LicenseDb($"Data Source={effectiveLicDbPath}"));
    builder.Services.AddSingleton<NotificationAlertService>();

    // Production CORS Whitelist
    var trustedOrigins = new[]
    {
        "https://abhishekmahant.in",
        "https://www.abhishekmahant.in",
        "https://license.abhishekmahant.in",
        "https://api.abhishekmahant.in"
    };

    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policy =>
        {
            policy.SetIsOriginAllowed(origin =>
            {
                if (string.IsNullOrWhiteSpace(origin)) return false;
                if (trustedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase)) return true;
                if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                {
                    if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                        uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                        uri.Host.StartsWith("192.168.") ||
                        uri.Host.StartsWith("10.") ||
                        uri.Host.StartsWith("172."))
                    {
                        return true;
                    }
                }
                return false;
            })
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
        });
    });

    // Production Rate Limiter (Protection against DDoS and automated scans)
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        {
            var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            return RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: clientIp,
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    AutoReplenishment = true,
                    PermitLimit = 150, // 150 requests per minute per IP
                    QueueLimit = 10,
                    Window = TimeSpan.FromMinutes(1)
                });
        });
    });

    var app = builder.Build();

    app.UseCors();
    app.UseRateLimiter();

    // Production Security Headers Middleware
    app.Use(async (context, next) =>
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        if (context.Request.IsHttps && !context.Response.Headers.ContainsKey("Strict-Transport-Security"))
        {
            context.Response.Headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
        }
        await next();
    });

    // Ensure database tables exist and apply migrations
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<PosDbContext>();
        db.Database.EnsureCreated();

        try
        {
            await HotelSyncEndpoints.EnsureHotelSyncSchemaAsync(db, useSqlite);
            await GuestReportingEndpoints.EnsureGuestReportingSchemaAsync(db, useSqlite);
            await KotCancellationEndpoints.EnsureKotCancellationSchemaAsync(db, useSqlite);
            await MasterRecoveryEndpoints.EnsureMasterRecoverySchemaAsync(db, useSqlite);
            if (!useSqlite)
            {
                await db.Database.ExecuteSqlRawAsync(@"
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""Subtotal"" numeric(18,2) DEFAULT 0 NOT NULL;
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""TaxRate"" numeric(5,2) DEFAULT 5.0 NOT NULL;
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""Cgst"" numeric(18,2) DEFAULT 0 NOT NULL;
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""Sgst"" numeric(18,2) DEFAULT 0 NOT NULL;
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""TotalTax"" numeric(18,2) DEFAULT 0 NOT NULL;
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""RoundOff"" numeric(18,2) DEFAULT 0 NOT NULL;
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""IsGstBill"" boolean DEFAULT TRUE NOT NULL;
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""CustomerName"" character varying(100);
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""CustomerPhone"" character varying(20);
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""CustomerGstin"" character varying(20);
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""TableId"" integer;
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""TableNumber"" character varying(50);
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""PaymentStatus"" character varying(50) DEFAULT 'Unpaid' NOT NULL;
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""PaymentMethod"" character varying(50) DEFAULT 'Cash' NOT NULL;
            ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""TransactionId"" character varying(100);
            UPDATE ""Orders"" SET ""Subtotal"" = ""Total"" WHERE ""Subtotal"" = 0;

            CREATE TABLE IF NOT EXISTS ""RestaurantTables"" (
                ""Id"" serial PRIMARY KEY,
                ""TableNumber"" character varying(50) NOT NULL UNIQUE,
                ""Capacity"" integer NOT NULL DEFAULT 4,
                ""Status"" character varying(50) NOT NULL DEFAULT 'Available',
                ""CurrentOrderId"" integer,
                ""CurrentBillAmount"" numeric(18,2) NOT NULL DEFAULT 0,
                ""LastPaymentStatus"" character varying(50) NOT NULL DEFAULT 'None',
                ""ActiveOrderJson"" text,
                ""UpdatedAt"" timestamptz NOT NULL DEFAULT now()
            );
            ALTER TABLE ""RestaurantTables"" ADD COLUMN IF NOT EXISTS ""ActiveOrderJson"" text;
            CREATE INDEX IF NOT EXISTS ""IX_RestaurantTables_Status"" ON ""RestaurantTables""(""Status"");

            CREATE TABLE IF NOT EXISTS ""PaymentRecords"" (
                ""Id"" serial PRIMARY KEY,
                ""PosOrderId"" character varying(100) NOT NULL UNIQUE,
                ""OrderId"" integer,
                ""InvoiceId"" character varying(100) NOT NULL,
                ""TableId"" integer,
                ""TableNumber"" character varying(50) NOT NULL DEFAULT 'Counter',
                ""Provider"" character varying(50) NOT NULL DEFAULT 'Paytm',
                ""ProviderQrId"" character varying(100),
                ""ProviderOrderId"" character varying(100) NOT NULL,
                ""Amount"" numeric(18,2) NOT NULL,
                ""PaidAmount"" numeric(18,2) NOT NULL DEFAULT 0,
                ""TransactionId"" character varying(100),
                ""PaymentStatus"" character varying(50) NOT NULL DEFAULT 'Pending',
                ""PaymentMode"" character varying(50) NOT NULL DEFAULT 'UPI',
                ""PayerVpa"" character varying(100),
                ""QrDataString"" text,
                ""QrImageBase64"" text,
                ""RawResponse"" text,
                ""ErrorMessage"" text,
                ""CreatedAt"" timestamptz NOT NULL DEFAULT now(),
                ""PaidAt"" timestamptz,
                ""ExpiresAt"" timestamptz NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ""IX_PaymentRecords_PosOrderId"" ON ""PaymentRecords""(""PosOrderId"");
            CREATE INDEX IF NOT EXISTS ""IX_PaymentRecords_ProviderOrderId"" ON ""PaymentRecords""(""ProviderOrderId"");
            CREATE INDEX IF NOT EXISTS ""IX_PaymentRecords_TransactionId"" ON ""PaymentRecords""(""TransactionId"");
            CREATE INDEX IF NOT EXISTS ""IX_PaymentRecords_TableNumber"" ON ""PaymentRecords""(""TableNumber"");
            CREATE INDEX IF NOT EXISTS ""IX_PaymentRecords_PaymentStatus"" ON ""PaymentRecords""(""PaymentStatus"");
            CREATE INDEX IF NOT EXISTS ""IX_PaymentRecords_CreatedAt"" ON ""PaymentRecords""(""CreatedAt"");

            CREATE TABLE IF NOT EXISTS ""Products"" (
                ""Id"" serial PRIMARY KEY,
                ""Name"" character varying(100) NOT NULL,
                ""ShortName"" character varying(50),
                ""ShortcutCode"" character varying(20),
                ""Barcode"" character varying(50),
                ""Category"" character varying(50) NOT NULL DEFAULT 'Food',
                ""Price"" numeric(18,2) NOT NULL DEFAULT 0,
                ""Stock"" integer NOT NULL DEFAULT 999,
                ""IsActive"" boolean NOT NULL DEFAULT TRUE
            );
            CREATE INDEX IF NOT EXISTS ""IX_Products_Name"" ON ""Products""(""Name"");
            CREATE INDEX IF NOT EXISTS ""IX_Products_ShortcutCode"" ON ""Products""(""ShortcutCode"");
            CREATE INDEX IF NOT EXISTS ""IX_Products_Barcode"" ON ""Products""(""Barcode"");

            CREATE TABLE IF NOT EXISTS ""KitchenOrders"" (
                ""Id"" serial PRIMARY KEY,
                ""OrderNumber"" character varying(100) NOT NULL,
                ""TableNumber"" character varying(50) NOT NULL DEFAULT 'Counter',
                ""Source"" character varying(50) NOT NULL DEFAULT 'Web Menu',
                ""CustomerName"" character varying(100),
                ""CustomerPhone"" character varying(50),
                ""Notes"" text,
                ""Status"" character varying(50) NOT NULL DEFAULT 'Pending',
                ""Priority"" integer NOT NULL DEFAULT 1,
                ""ItemsJson"" text NOT NULL DEFAULT '[]',
                ""CreatedAt"" timestamptz NOT NULL DEFAULT now(),
                ""StartedCookingAt"" timestamptz,
                ""ReadyAt"" timestamptz,
                ""CompletedAt"" timestamptz
            );
            CREATE INDEX IF NOT EXISTS ""IX_KitchenOrders_Status"" ON ""KitchenOrders""(""Status"");
            CREATE INDEX IF NOT EXISTS ""IX_KitchenOrders_Priority"" ON ""KitchenOrders""(""Priority"");
        ");
        }

        // Seed default tables if empty
        if (!await db.RestaurantTables.AnyAsync())
        {
            db.RestaurantTables.AddRange(new[]
            {
                new RestaurantTable { TableNumber = "T-01", Capacity = 2, Status = TableStatuses.Available },
                new RestaurantTable { TableNumber = "T-02", Capacity = 4, Status = TableStatuses.Available },
                new RestaurantTable { TableNumber = "T-03", Capacity = 4, Status = TableStatuses.Available },
                new RestaurantTable { TableNumber = "T-04", Capacity = 6, Status = TableStatuses.Available },
                new RestaurantTable { TableNumber = "T-05", Capacity = 6, Status = TableStatuses.Available },
                new RestaurantTable { TableNumber = "T-06", Capacity = 8, Status = TableStatuses.Available },
                new RestaurantTable { TableNumber = "T-07", Capacity = 4, Status = TableStatuses.Available },
                new RestaurantTable { TableNumber = "T-08", Capacity = 4, Status = TableStatuses.Available },
                new RestaurantTable { TableNumber = "Parcel / Counter", Capacity = 1, Status = TableStatuses.Available }
            });
            await db.SaveChangesAsync();
        }

        // Seed default products with shortcuts if empty
        if (!await db.Products.AnyAsync())
        {
            db.Products.AddRange(new[]
            {
                new PosProduct { Name = "Beer Can", Price = 150m, Category = "Beverages", ShortcutCode = "BEE", ShortName = "Beer Can", Barcode = "8901234000101", Stock = 50 },
                new PosProduct { Name = "Beer Bottle", Price = 220m, Category = "Beverages", ShortcutCode = "BEE", ShortName = "Beer Bottle", Barcode = "8901234000102", Stock = 40 },
                new PosProduct { Name = "Chicken Pizza", Price = 249m, Category = "Food", ShortcutCode = "CP", ShortName = "Chicken Pizza", Barcode = "8901234000103", Stock = 35 },
                new PosProduct { Name = "Cold Coffee", Price = 89m, Category = "Beverages", ShortcutCode = "CCF", ShortName = "Cold Coffee", Barcode = "8901234000105", Stock = 60 },
                new PosProduct { Name = "Veg Burger", Price = 99m, Category = "Food", ShortcutCode = "VB", ShortName = "Veg Burger", Barcode = "8901234000104", Stock = 50 },
                new PosProduct { Name = "Pizza Margherita", Price = 199m, Category = "Food", ShortcutCode = "PIZ", ShortName = "Pizza Margherita", Barcode = "8901234000106", Stock = 45 },
                new PosProduct { Name = "Hakka Noodles", Price = 149m, Category = "Food", ShortcutCode = "HN", ShortName = "Hakka Noodles", Barcode = "8901234000107", Stock = 50 },
                new PosProduct { Name = "Veg Biryani", Price = 180m, Category = "Food", ShortcutCode = "BIR", ShortName = "Veg Biryani", Barcode = "8901234000108", Stock = 40 },
                new PosProduct { Name = "Hot Coffee", Price = 59m, Category = "Beverages", ShortcutCode = "COF", ShortName = "Hot Coffee", Barcode = "8901234000110", Stock = 100 },
                new PosProduct { Name = "Masala Chai", Price = 25m, Category = "Beverages", ShortcutCode = "CHA", ShortName = "Masala Chai", Barcode = "8901234000111", Stock = 100 },
                new PosProduct { Name = "Crispy French Fries", Price = 89m, Category = "Snacks", ShortcutCode = "FF", ShortName = "French Fries", Barcode = "8901234000112", Stock = 70 },
                new PosProduct { Name = "Blueberry Muffin", Price = 60m, Category = "Bakery", ShortcutCode = "MUF", ShortName = "Muffin", Barcode = "8901234000113", Stock = 30 }
            });
            await db.SaveChangesAsync();
        }
    }
    catch (Exception ex)
    {
        Log.Warning(ex, "[Database Migration Warning]");
    }
}

app.MapGet("/", () => $"Restaurant POS Local API Running (.NET 10 & {(useSqlite ? "SQLite" : "PostgreSQL")} on {listenUrl})");

// Initialize License Database
try
{
    using var licScope = app.Services.CreateScope();
    var licDb = licScope.ServiceProvider.GetRequiredService<LicenseDb>();
    await licDb.InitializeAsync();
    Log.Information("License Server database initialized successfully at {Path}", effectiveLicDbPath);
}
catch (Exception ex)
{
    Log.Warning(ex, "Failed to initialize LicenseDb.");
}

// Map License Server API & Developer Web Portal
app.MapLicenseEndpoints();
app.MapHotelSyncEndpoints(useSqlite);
app.MapGuestReportingEndpoints(useSqlite);
app.MapKotCancellationEndpoints(useSqlite);
app.MapMasterRecoveryEndpoints(builder.Configuration, useSqlite);
app.MapPostgresBackupEndpoints(builder.Configuration, useSqlite);

// Requirement 7: Health Endpoint
app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    service = "RestaurantPOSApi",
    version = "1.0.0",
    machine = Environment.MachineName,
    timestamp = DateTime.UtcNow
}));

// Requirement 8: Database Health Endpoint
app.MapGet("/health/database", async (PosDbContext db) =>
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync();
        var orderCount = canConnect ? await db.Orders.CountAsync() : -1;
        return Results.Ok(new
        {
            status = canConnect ? "Healthy" : "Degraded",
            provider = useSqlite ? "SQLite" : "PostgreSQL",
            canConnect = canConnect,
            totalOrders = orderCount,
            timestamp = DateTime.UtcNow
        });
    }
    catch (Exception ex)
    {
        return Results.Json(new { status = "Unhealthy", provider = useSqlite ? "SQLite" : "PostgreSQL", error = ex.Message }, statusCode: 500);
    }
});

app.MapGet("/api/health", async (PosDbContext db) =>
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync();
        var orderCount = canConnect ? await db.Orders.CountAsync() : -1;
        return Results.Ok(new
        {
            Status = canConnect ? "Healthy" : "Degraded",
            Database = useSqlite ? "SQLite" : "PostgreSQL",
            CanConnect = canConnect,
            TotalOrders = orderCount,
            Timestamp = DateTime.UtcNow
        });
    }
    catch (Exception ex)
    {
        return Results.Json(new { Status = "Unhealthy", Error = ex.Message }, statusCode: 500);
    }
});

app.MapGet("/api/menu", async (PosDbContext db) =>
{
    var products = await db.Products
        .Where(p => p.IsActive)
        .OrderBy(p => p.Category)
        .ThenBy(p => p.Name)
        .ToListAsync();
    return Results.Ok(products);
});

// Quick Product Search API (Requirement 13)
app.MapGet("/api/products/quick-search", async (string? query, PosDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(query))
        return Results.Ok(Array.Empty<object>());

    var q = query.Trim().ToLower();

    var products = await db.Products
        .Where(p => p.IsActive)
        .ToListAsync();

    // Priority matching (Requirement 7):
    // a. Exact barcode match
    // b. Exact shortcut match
    // c. Exact product name
    // d. Product name starts with typed text
    // e. Shortcut code starts with typed text
    // f. Product name contains typed text
    // g. Category name contains typed text
    var results = products
        .Select(p => new
        {
            Product = p,
            Score = (p.Barcode != null && p.Barcode.ToLower() == q) ? 1 :
                    (p.ShortcutCode != null && p.ShortcutCode.ToLower() == q) ? 2 :
                    (p.Name.ToLower() == q) ? 3 :
                    (p.Name.ToLower().StartsWith(q)) ? 4 :
                    ((p.ShortcutCode != null && p.ShortcutCode.ToLower().StartsWith(q)) ? 5 :
                    (p.Name.ToLower().Contains(q) ? 6 :
                    (p.Category.ToLower().Contains(q) ? 7 : 99)))
        })
        .Where(x => x.Score < 99)
        .OrderBy(x => x.Score)
        .ThenBy(x => x.Product.Name)
        .Take(15)
        .Select(x => new
        {
            Id = x.Product.Id,
            ProductName = x.Product.Name,
            ShortcutCode = x.Product.ShortcutCode ?? "",
            CategoryName = x.Product.Category,
            Price = x.Product.Price,
            Stock = x.Product.Stock
        });

    return Results.Ok(results);
});

// Offline orders sync to PostgreSQL (Idempotent single order)
app.MapPost("/api/sync/orders", async (
    SyncOrderRequest request,
    PosDbContext db) =>
{
    if (request.ClientOrderId == Guid.Empty ||
        request.Items == null || request.Items.Count == 0)
        return Results.BadRequest(new { Error = "Invalid order: ClientOrderId and at least one item are required." });

    if (request.Items.Any(x =>
        string.IsNullOrWhiteSpace(x.Name) ||
        x.Quantity <= 0 || x.Price < 0))
        return Results.BadRequest(new { Error = "Invalid order items: Name, Quantity > 0, Price >= 0 are required." });

    // Idempotency check: prevent duplicate insertion
    var existing = await db.Orders
        .Include(x => x.Items)
        .FirstOrDefaultAsync(x => x.ClientOrderId == request.ClientOrderId);

    if (existing != null)
    {
        return Results.Ok(new
        {
            existing.Id,
            existing.ClientOrderId,
            existing.Total,
            Status = "Already Synced"
        });
    }

    // Ensure UTC timestamp for PostgreSQL timestamptz compatibility
    var utcOrderDate = request.OrderDate.Kind == DateTimeKind.Utc
        ? request.OrderDate
        : DateTime.SpecifyKind(request.OrderDate, DateTimeKind.Utc);

    var itemSum = request.Items.Sum(x => x.Price * x.Quantity);
    var subtotal = request.Subtotal > 0 ? request.Subtotal : itemSum;
    var total = request.Total > 0 
        ? request.Total 
        : (request.Subtotal > 0 ? (subtotal + request.TotalTax + request.RoundOff) : itemSum);

    var order = new PosOrder
    {
        ClientOrderId = request.ClientOrderId,
        OrderNumber = request.OrderNumber,
        OrderDate = utcOrderDate,
        Total = total,
        Subtotal = subtotal,
        TaxRate = request.TaxRate,
        Cgst = request.Cgst,
        Sgst = request.Sgst,
        TotalTax = request.TotalTax,
        RoundOff = request.RoundOff,
        IsGstBill = request.IsGstBill,
        CustomerName = request.CustomerName,
        CustomerPhone = request.CustomerPhone,
        CustomerGstin = request.CustomerGstin,
        Items = request.Items.Select(x => new PosOrderItem
        {
            Name = x.Name,
            Price = x.Price,
            Quantity = x.Quantity
        }).ToList()
    };

    db.Orders.Add(order);
    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        order.Id,
        order.ClientOrderId,
        order.Total,
        Status = "Synced"
    });
});

// Offline orders sync to PostgreSQL (Batch)
app.MapPost("/api/sync/orders/batch", async (
    List<SyncOrderRequest> requests,
    PosDbContext db) =>
{
    if (requests == null || requests.Count == 0)
        return Results.BadRequest(new { Error = "Request list cannot be empty." });

    var results = new List<object>();

    foreach (var request in requests)
    {
        if (request.ClientOrderId == Guid.Empty || request.Items == null || request.Items.Count == 0)
        {
            results.Add(new { request.ClientOrderId, Status = "Failed", Error = "Invalid order payload." });
            continue;
        }

        var existing = await db.Orders.FirstOrDefaultAsync(x => x.ClientOrderId == request.ClientOrderId);
        if (existing != null)
        {
            results.Add(new { existing.Id, existing.ClientOrderId, existing.Total, Status = "Already Synced" });
            continue;
        }

        var utcOrderDate = request.OrderDate.Kind == DateTimeKind.Utc
            ? request.OrderDate
            : DateTime.SpecifyKind(request.OrderDate, DateTimeKind.Utc);

        var itemSum = request.Items.Sum(x => x.Price * x.Quantity);
        var subtotal = request.Subtotal > 0 ? request.Subtotal : itemSum;
        var total = request.Total > 0 
            ? request.Total 
            : (request.Subtotal > 0 ? (subtotal + request.TotalTax + request.RoundOff) : itemSum);

        var order = new PosOrder
        {
            ClientOrderId = request.ClientOrderId,
            OrderNumber = request.OrderNumber,
            OrderDate = utcOrderDate,
            Total = total,
            Subtotal = subtotal,
            TaxRate = request.TaxRate,
            Cgst = request.Cgst,
            Sgst = request.Sgst,
            TotalTax = request.TotalTax,
            RoundOff = request.RoundOff,
            IsGstBill = request.IsGstBill,
            CustomerName = request.CustomerName,
            CustomerPhone = request.CustomerPhone,
            CustomerGstin = request.CustomerGstin,
            Items = request.Items.Select(x => new PosOrderItem
            {
                Name = x.Name,
                Price = x.Price,
                Quantity = x.Quantity
            }).ToList()
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync();

        results.Add(new { order.Id, order.ClientOrderId, order.Total, Status = "Synced" });
    }

    return Results.Ok(results);
});

// All Orders
app.MapGet("/api/orders", async (PosDbContext db) =>
    await db.Orders
        .Include(x => x.Items)
        .OrderByDescending(x => x.OrderDate)
        .ToListAsync());

// Daily Sales
app.MapGet("/api/reports/daily", async (PosDbContext db) =>
{
    var today = DateTime.UtcNow.Date;

    var orders = await db.Orders
        .Where(x => x.OrderDate >= today &&
                    x.OrderDate < today.AddDays(1))
        .ToListAsync();

    return Results.Ok(new
    {
        TotalOrders = orders.Count,
        TotalSales = orders.Sum(x => x.Total)
    });
});

// Comprehensive Sales Summary for Android POS Report App
app.MapGet("/api/reports/summary", async (PosDbContext db) =>
{
    var today = DateTime.UtcNow.Date;
    var allOrders = await db.Orders
        .Include(x => x.Items)
        .OrderByDescending(x => x.OrderDate)
        .ToListAsync();

    var todayOrders = allOrders
        .Where(x => x.OrderDate >= today && x.OrderDate < today.AddDays(1))
        .ToList();

    var totalSales = allOrders.Sum(x => x.Total);
    var totalOrdersCount = allOrders.Count;
    var todaySales = todayOrders.Sum(x => x.Total);
    var todayOrdersCount = todayOrders.Count;
    var avgOrder = totalOrdersCount > 0 ? totalSales / totalOrdersCount : 0m;

    var allCategories = new[]
    {
        new { Name = "Food", Icon = "🍕", Color = "#F97316" },
        new { Name = "Beverages", Icon = "☕", Color = "#06B6D4" },
        new { Name = "Snacks", Icon = "🍟", Color = "#8B5CF6" },
        new { Name = "Bakery", Icon = "🥖", Color = "#EAB308" },
        new { Name = "Sweets", Icon = "🍡", Color = "#EC4899" },
        new { Name = "Packed Food", Icon = "🍪", Color = "#10B981" },
        new { Name = "Mineral Water", Icon = "💧", Color = "#3B82F6" },
        new { Name = "Soft Drinks", Icon = "🥤", Color = "#EF4444" }
    };

    string ResolveCategory(string itemName)
    {
        var n = (itemName ?? "").ToLowerInvariant().Trim();
        if (n.Contains("water") || n.Contains("kinley") || n.Contains("bisleri") || n.Contains("sparkling")) return "Mineral Water";
        if (n.Contains("coca") || n.Contains("cola") || n.Contains("sprite") || n.Contains("thums") || n.Contains("red bull") || n.Contains("soda") || n.Contains("soft drink") || n.Contains("energy drink")) return "Soft Drinks";
        if (n.Contains("tea") || n.Contains("chai") || n.Contains("coffee") || n.Contains("iced tea") || n.Contains("beverage")) return "Beverages";
        if (n.Contains("fries") || n.Contains("samosa") || n.Contains("sandwich") || n.Contains("pakoda") || n.Contains("puff") || n.Contains("snack")) return "Snacks";
        if (n.Contains("bread") || n.Contains("croissant") || n.Contains("brownie") || n.Contains("muffin") || n.Contains("cake") || n.Contains("bakery")) return "Bakery";
        if (n.Contains("jamun") || n.Contains("rasgulla") || n.Contains("katli") || n.Contains("ice cream") || n.Contains("rasmalai") || n.Contains("sweet") || n.Contains("halwa") || n.Contains("dessert")) return "Sweets";
        if (n.Contains("chips") || n.Contains("almond") || n.Contains("peanuts") || n.Contains("cookies") || n.Contains("packed") || n.Contains("namkeen")) return "Packed Food";
        return "Food";
    }

    var catSalesGroup = allOrders
        .SelectMany(x => x.Items)
        .GroupBy(x => ResolveCategory(x.Name))
        .ToDictionary(
            g => g.Key,
            g => new
            {
                Sales = g.Sum(i => i.Price * i.Quantity),
                Quantity = g.Sum(i => i.Quantity)
            }
        );

    var categorySales = allCategories.Select(cat =>
    {
        catSalesGroup.TryGetValue(cat.Name, out var stats);
        var sales = stats?.Sales ?? 0m;
        var qty = stats?.Quantity ?? 0;
        var pct = totalSales > 0 ? Math.Round((double)(sales / totalSales * 100m), 1) : 0.0;
        return new
        {
            Category = cat.Name,
            TotalSales = sales,
            Quantity = qty,
            Percentage = pct,
            Color = cat.Color,
            Icon = cat.Icon
        };
    }).OrderByDescending(x => x.TotalSales).ToList();

    var itemSales = allOrders
        .SelectMany(x => x.Items)
        .GroupBy(x => x.Name)
        .Select(g => new
        {
            Name = g.Key,
            Category = ResolveCategory(g.Key),
            Quantity = g.Sum(i => i.Quantity),
            TotalSales = g.Sum(i => i.Price * i.Quantity)
        })
        .OrderByDescending(x => x.TotalSales)
        .ToList();

    var topItem = itemSales.FirstOrDefault()?.Name ?? "None";

    var recentOrders = allOrders.Take(20).Select(o => new
    {
        o.Id,
        o.OrderNumber,
        o.OrderDate,
        o.Total,
        o.Subtotal,
        o.TaxRate,
        o.Cgst,
        o.Sgst,
        o.TotalTax,
        o.RoundOff,
        o.IsGstBill,
        o.CustomerName,
        ItemCount = o.Items.Count,
        Items = o.Items.Select(i => new { i.Name, i.Price, i.Quantity }).ToList()
    }).ToList();

    return Results.Ok(new
    {
        TotalSales = totalSales,
        TotalOrders = totalOrdersCount,
        TodaySales = todaySales,
        TodayOrders = todayOrdersCount,
        AverageOrder = avgOrder,
        TopItem = topItem,
        CategorySales = categorySales,
        ItemSales = itemSales,
        RecentOrders = recentOrders
    });
});

// Complete Detailed Item-Wise Sales & Profitability Report
app.MapGet("/api/reports/item-wise", async (PosDbContext db, string? period, string? category, DateTime? startDate, DateTime? endDate, string? search) =>
{
    var query = db.Orders.Include(x => x.Items).AsQueryable();
    var now = DateTime.UtcNow;

    if (startDate.HasValue && endDate.HasValue)
    {
        var s = startDate.Value.Date;
        var e = endDate.Value.Date.AddDays(1);
        query = query.Where(o => o.OrderDate >= s && o.OrderDate < e);
    }
    else if (string.Equals(period, "Yesterday", StringComparison.OrdinalIgnoreCase))
    {
        var yStart = now.Date.AddDays(-1);
        var yEnd = now.Date;
        query = query.Where(o => o.OrderDate >= yStart && o.OrderDate < yEnd);
    }
    else if (string.Equals(period, "Today", StringComparison.OrdinalIgnoreCase))
    {
        query = query.Where(o => o.OrderDate >= now.Date && o.OrderDate < now.Date.AddDays(1));
    }
    else if (string.Equals(period, "7Days", StringComparison.OrdinalIgnoreCase))
    {
        var d = now.Date.AddDays(-7);
        query = query.Where(o => o.OrderDate >= d);
    }
    else if (string.Equals(period, "30Days", StringComparison.OrdinalIgnoreCase))
    {
        var d = now.Date.AddDays(-30);
        query = query.Where(o => o.OrderDate >= d);
    }

    var orders = await query.ToListAsync();
    var allItems = orders.SelectMany(o => o.Items).ToList();
    var totalGross = allItems.Sum(i => i.Price * i.Quantity);

    string ResolveCat(string n)
    {
        var l = (n ?? "").ToLowerInvariant().Trim();
        if (l.Contains("water") || l.Contains("kinley") || l.Contains("bisleri")) return "Mineral Water";
        if (l.Contains("coca") || l.Contains("cola") || l.Contains("sprite") || l.Contains("soda")) return "Soft Drinks";
        if (l.Contains("tea") || l.Contains("chai") || l.Contains("coffee")) return "Beverages";
        if (l.Contains("fries") || l.Contains("samosa") || l.Contains("sandwich")) return "Snacks";
        if (l.Contains("bread") || l.Contains("cake") || l.Contains("muffin")) return "Bakery";
        if (l.Contains("jamun") || l.Contains("sweet") || l.Contains("ice cream")) return "Sweets";
        if (l.Contains("chips") || l.Contains("peanuts") || l.Contains("namkeen")) return "Packed Food";
        return "Food";
    }

    var itemGroups = allItems
        .GroupBy(i => i.Name)
        .Select(g =>
        {
            var cat = ResolveCat(g.Key);
            var qty = g.Sum(x => x.Quantity);
            var gross = g.Sum(x => x.Price * x.Quantity);
            var ordersCount = g.Select(x => x.OrderId).Distinct().Count();
            var tax = Math.Round(gross * 0.05m, 2);
            var pct = totalGross > 0 ? Math.Round((double)(gross / totalGross * 100m), 1) : 0.0;
            var avgPrice = qty > 0 ? Math.Round(gross / qty, 2) : 0m;

            return new
            {
                Name = g.Key,
                Category = cat,
                HsnCode = "996331",
                Quantity = qty,
                OrderCount = ordersCount,
                UnitPrice = avgPrice,
                GrossSales = gross,
                TaxAmount = tax,
                NetSales = gross,
                RevenueSharePercentage = pct
            };
        })
        .ToList();

    if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "All", StringComparison.OrdinalIgnoreCase))
    {
        itemGroups = itemGroups.Where(i => string.Equals(i.Category, category, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    if (!string.IsNullOrWhiteSpace(search))
    {
        itemGroups = itemGroups.Where(i => i.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                                           i.Category.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    var sorted = itemGroups.OrderByDescending(x => x.NetSales).Select((x, index) => new
    {
        Rank = index + 1,
        RankBadge = index switch { 0 => "🥇 1", 1 => "🥈 2", 2 => "🥉 3", _ => $"#{index + 1}" },
        x.Name,
        x.Category,
        x.HsnCode,
        x.Quantity,
        x.OrderCount,
        x.UnitPrice,
        x.GrossSales,
        x.TaxAmount,
        x.NetSales,
        x.RevenueSharePercentage,
        Velocity = index < 3 || x.Quantity >= 20 ? "🔥 High Demand" : (index < 7 ? "⚡ Steady" : "💤 Slow Mover")
    }).ToList();

    return Results.Ok(new
    {
        Period = period ?? "All",
        TotalUniqueItems = sorted.Count,
        TotalUnitsSold = sorted.Sum(x => x.Quantity),
        TotalGrossSales = sorted.Sum(x => x.GrossSales),
        TotalTax = sorted.Sum(x => x.TaxAmount),
        TotalNetSales = sorted.Sum(x => x.NetSales),
        Items = sorted
    });
});

// Direct APK Download endpoint for Android Mobile Devices
app.MapGet("/download", () =>
{
    var apkPath = @"D:\PosAndroid\POS-Reports.apk";
    if (!File.Exists(apkPath))
        return Results.NotFound(new { Error = "APK not found." });
    return Results.File(apkPath, "application/vnd.android.package-archive", "POS-Reports.apk");
});

// Reset All Orders and Sales Data for Testing (0 se start)
app.MapPost("/api/orders/reset", async (PosDbContext db) =>
{
    try
    {
        await db.Database.ExecuteSqlRawAsync(@"
            TRUNCATE TABLE ""OrderItems"" CASCADE;
            TRUNCATE TABLE ""Orders"" CASCADE;
        ");
        return Results.Ok(new { Success = true, Message = "All sales and orders data have been reset to 0." });
    }
    catch
    {
        db.OrderItems.RemoveRange(db.OrderItems);
        db.Orders.RemoveRange(db.Orders);
        await db.SaveChangesAsync();
        return Results.Ok(new { Success = true, Message = "All sales and orders data have been reset to 0 via EF." });
    }
});

// =========================================================================
// Dynamic UPI QR Payment & Table Management Endpoints (Requirements 1-11)
// =========================================================================

// SignalR Hub mapping for real-time payment confirmations & table updates
app.MapHub<PaymentHub>("/hubs/payments");

// 1. Generate Dynamic UPI QR Code for specific bill and amount
app.MapPost("/api/payments/dynamic-qr", async (CreateDynamicQrRequest request, PaymentService paymentService) =>
{
    var result = await paymentService.CreateQrPaymentAsync(request);
    return result.Success ? Results.Ok(result) : Results.BadRequest(result);
});

// 2. Query / Verify Transaction Status (official gateway check)
app.MapGet("/api/payments/{posOrderId}/status", async (string posOrderId, PaymentService paymentService) =>
{
    var result = await paymentService.CheckAndVerifyStatusAsync(posOrderId);
    return Results.Ok(result);
});

// 3. Verify Payment with explicit UTR / Transaction ID
app.MapPost("/api/payments/verify", async (VerifyPaymentRequest request, PaymentService paymentService) =>
{
    var result = await paymentService.CheckAndVerifyStatusAsync(request.PosOrderId, request.TransactionId);
    return Results.Ok(result);
});

// 4. Simulate Customer Mobile Payment Success (for automated tests, sandbox & demo)
app.MapPost("/api/payments/simulate-success", async (SimulatePaymentRequest request, PaymentService paymentService) =>
{
    var txnId = string.IsNullOrWhiteSpace(request.TransactionId)
        ? $"UPI{DateTime.UtcNow:yyyyMMddHHmmss}{Random.Shared.Next(100, 999)}"
        : request.TransactionId;

    var result = await paymentService.CheckAndVerifyStatusAsync(request.PosOrderId, txnId);
    return Results.Ok(result);
});

// 5. Official Paytm Webhook Callback
app.MapPost("/api/payments/paytm/webhook", async (HttpRequest httpRequest, PaymentService paymentService) =>
{
    using var reader = new StreamReader(httpRequest.Body);
    var body = await reader.ReadToEndAsync();
    var headers = httpRequest.Headers.ToDictionary(h => h.Key, h => h.Value.ToString());
    var result = await paymentService.ProcessWebhookAsync(body, headers);
    return Results.Ok(result);
});

// 6. Table-wise Payment Reconciliation Report (Requirement 8)
app.MapGet("/api/reports/table-payments", async (
    DateTime? startDate,
    DateTime? endDate,
    string? table,
    string? status,
    PaymentService paymentService) =>
{
    var report = await paymentService.GetTableWisePaymentReportAsync(startDate, endDate, table, status);
    return Results.Ok(report);
});

// 7. Get All Restaurant Tables & Status
app.MapGet("/api/tables", async (PosDbContext db) =>
{
    var tables = await db.RestaurantTables.OrderBy(t => t.Id).ToListAsync();
    return Results.Ok(tables);
});

// 8. Update Table Status Manually
app.MapPost("/api/tables/{tableNumber}/status", async (
    string tableNumber, 
    UpdateTableStatusRequest req, 
    PosDbContext db, 
    IHubContext<PaymentHub> hub) =>
{
    var table = await db.RestaurantTables.FirstOrDefaultAsync(t => t.TableNumber == tableNumber);
    if (table == null) return Results.NotFound(new { Error = "Table not found." });

    table.Status = req.Status;
    if (req.CurrentBillAmount.HasValue)
    {
        table.CurrentBillAmount = req.CurrentBillAmount.Value;
    }
    else if (req.Status == "Available")
    {
        table.CurrentBillAmount = 0m;
    }

    if (req.PaymentStatus != null)
    {
        table.LastPaymentStatus = req.PaymentStatus;
    }
    else if (req.Status == "Available")
    {
        table.LastPaymentStatus = "None";
    }

    if (req.CurrentOrderId.HasValue)
    {
        table.CurrentOrderId = req.CurrentOrderId.Value;
    }
    else if (req.Status == "Available")
    {
        table.CurrentOrderId = null;
    }

    if (req.ActiveOrderJson != null || req.Status == "Available")
    {
        table.ActiveOrderJson = req.Status == "Available" ? null : req.ActiveOrderJson;
    }

    table.UpdatedAt = DateTime.UtcNow;
    await db.SaveChangesAsync();

    await hub.Clients.All.SendAsync("TableStatusUpdated", table);
    return Results.Ok(table);
});

app.MapGet("/api/tables/{tableNumber}", async (string tableNumber, PosDbContext db) =>
{
    var table = await db.RestaurantTables.FirstOrDefaultAsync(t => t.TableNumber == tableNumber);
    return table != null ? Results.Ok(table) : Results.NotFound();
});

// 9. Table Transfer (Shift Customer to Another Table)
app.MapPost("/api/tables/transfer", async (
    TableTransferRequest req,
    PosDbContext db,
    IHubContext<PaymentHub> hub) =>
{
    if (string.IsNullOrWhiteSpace(req.FromTable) || string.IsNullOrWhiteSpace(req.ToTable))
        return Results.BadRequest(new TableTransferResult { Success = false, Message = "Source and destination table are required." });

    if (req.FromTable.Equals(req.ToTable, StringComparison.OrdinalIgnoreCase))
        return Results.BadRequest(new TableTransferResult { Success = false, Message = "Source and destination table cannot be the same." });

    var source = await db.RestaurantTables.FirstOrDefaultAsync(t => t.TableNumber == req.FromTable);
    var dest = await db.RestaurantTables.FirstOrDefaultAsync(t => t.TableNumber == req.ToTable);

    if (source == null) return Results.NotFound(new TableTransferResult { Success = false, Message = $"Source table {req.FromTable} not found." });
    if (dest == null) return Results.NotFound(new TableTransferResult { Success = false, Message = $"Destination table {req.ToTable} not found." });

    decimal transferredAmount = source.CurrentBillAmount;
    string oldStatus = source.Status;
    int? orderId = source.CurrentOrderId;
    string paymentStatus = source.LastPaymentStatus;

    // Destination gets the source's bill & status
    dest.Status = oldStatus == TableStatuses.Available ? TableStatuses.Occupied : oldStatus;
    dest.CurrentBillAmount += transferredAmount;
    dest.CurrentOrderId = orderId ?? dest.CurrentOrderId;
    dest.LastPaymentStatus = paymentStatus;
    dest.UpdatedAt = DateTime.UtcNow;

    // Source table becomes Available & cleared
    source.Status = TableStatuses.Available;
    source.CurrentBillAmount = 0m;
    source.CurrentOrderId = null;
    source.LastPaymentStatus = "None";
    source.UpdatedAt = DateTime.UtcNow;

    // Update any pending orders on the source table
    var pendingOrders = await db.Orders
        .Where(o => o.TableNumber == req.FromTable && o.PaymentStatus != "Paid")
        .ToListAsync();

    foreach (var o in pendingOrders)
    {
        o.TableNumber = req.ToTable;
        o.TableId = dest.Id;
    }

    // Update any pending payment records for this table
    var pendingPayments = await db.PaymentRecords
        .Where(p => p.TableNumber == req.FromTable && p.PaymentStatus == PaymentStatuses.Pending)
        .ToListAsync();

    foreach (var p in pendingPayments)
    {
        p.TableNumber = req.ToTable;
        p.TableId = dest.Id;
    }

    await db.SaveChangesAsync();

    // Broadcast real-time updates to all connected terminals
    await hub.Clients.All.SendAsync("TableStatusUpdated", source);
    await hub.Clients.All.SendAsync("TableStatusUpdated", dest);
    await hub.Clients.All.SendAsync("TableTransferred", new
    {
        FromTable = req.FromTable,
        ToTable = req.ToTable,
        Amount = transferredAmount,
        Reason = req.Reason
    });

    return Results.Ok(new TableTransferResult
    {
        Success = true,
        Message = $"Table successfully transferred from {req.FromTable} to {req.ToTable}.",
        FromTable = req.FromTable,
        ToTable = req.ToTable,
        TransferredAmount = transferredAmount,
        NewStatus = dest.Status,
        TransferredAt = DateTime.UtcNow
    });
});

// ==========================================
// DIGITAL MENU & TABLE QR SCAN ORDERING API
// ==========================================

// Web link opened when customer scans Table QR Standee
app.MapGet("/menu", (string? table) =>
{
    var html = MyApi.Services.DigitalMenuHtmlGenerator.Render(table);
    return Results.Content(html, "text/html", System.Text.Encoding.UTF8);
});

// Dynamic QR code generator returning PNG bytes
app.MapGet("/api/menu/qr", (string data) =>
{
    if (string.IsNullOrWhiteSpace(data)) return Results.BadRequest("Data string is required.");
    using var qrGenerator = new QRCoder.QRCodeGenerator();
    using var qrData = qrGenerator.CreateQrCode(data, QRCoder.QRCodeGenerator.ECCLevel.Q);
    using var qrCode = new QRCoder.PngByteQRCode(qrData);
    byte[] bytes = qrCode.GetGraphic(20);
    return Results.File(bytes, "image/png");
});

// Customer places order from digital menu -> instantly alerts Desktop POS
app.MapPost("/api/menu/order", async (PlaceTableOrderRequest req, PosDbContext db, IHubContext<PaymentHub> hub) =>
{
    if (string.IsNullOrWhiteSpace(req.TableNumber) || req.Items == null || req.Items.Count == 0)
    {
        return Results.BadRequest(new { success = false, message = "Table number and at least 1 food item are required." });
    }

    var tableNum = req.TableNumber.Trim();
    var table = await db.RestaurantTables.FirstOrDefaultAsync(t => t.TableNumber == tableNum);
    if (table == null)
    {
        table = new RestaurantTable
        {
            TableNumber = tableNum,
            Capacity = 4,
            Status = "Available",
            CurrentBillAmount = 0m,
            UpdatedAt = DateTime.UtcNow
        };
        db.RestaurantTables.Add(table);
        await db.SaveChangesAsync();
    }

    var existingItems = ParseActiveOrderJson(table.ActiveOrderJson);

    foreach (var item in req.Items)
    {
        var match = existingItems.FirstOrDefault(i => string.Equals(i.Name, item.Name, StringComparison.OrdinalIgnoreCase));
        if (match != null)
        {
            match.Quantity += item.Quantity;
        }
        else
        {
            existingItems.Add(new PlaceOrderItemDto
            {
                Name = item.Name,
                Price = item.Price,
                Quantity = item.Quantity
            });
        }
    }

    var subtotal = existingItems.Sum(i => i.Price * i.Quantity);
    var cgst = Math.Round(subtotal * 0.025m, 2);
    var sgst = Math.Round(subtotal * 0.025m, 2);
    var rawTotal = subtotal + cgst + sgst;
    var grandTotal = Math.Round(rawTotal, MidpointRounding.AwayFromZero);

    table.Status = "Occupied";
    table.CurrentBillAmount = grandTotal;
    table.LastPaymentStatus = "Pending";
    table.ActiveOrderJson = System.Text.Json.JsonSerializer.Serialize(existingItems);
    table.UpdatedAt = DateTime.UtcNow;

    await db.SaveChangesAsync();

    var notification = new OnlineOrderNotificationDto
    {
        OrderNumber = $"ONL-{DateTime.Now:yyyyMMddHHmmss}-{tableNum}",
        TableNumber = tableNum,
        CustomerName = string.IsNullOrWhiteSpace(req.CustomerName) ? "Customer" : req.CustomerName.Trim(),
        CustomerPhone = req.CustomerPhone,
        Notes = req.Notes,
        TotalAmount = req.Items.Sum(i => i.Price * i.Quantity),
        Items = req.Items,
        CreatedAt = DateTime.UtcNow
    };

    // Save Kitchen Order for Kitchen Display System (KDS) Android App
    var kitchenItems = req.Items.Select(i => new KitchenOrderItem
    {
        Name = i.Name,
        Quantity = i.Quantity,
        Notes = req.Notes,
        IsDone = false
    }).ToList();

    var kitchenOrder = new KitchenOrder
    {
        OrderNumber = notification.OrderNumber,
        TableNumber = tableNum,
        Source = "Web Menu",
        CustomerName = notification.CustomerName,
        CustomerPhone = req.CustomerPhone,
        Notes = req.Notes,
        Status = "Pending",
        Priority = 1,
        ItemsJson = System.Text.Json.JsonSerializer.Serialize(kitchenItems),
        CreatedAt = DateTime.UtcNow
    };

    db.KitchenOrders.Add(kitchenOrder);
    await db.SaveChangesAsync();

    // Broadcast online order and kitchen order to POS & Kitchen Android terminals
    await hub.Clients.All.SendAsync("OnlineOrderReceived", notification);
    await hub.Clients.All.SendAsync("NewKitchenOrder", kitchenOrder);
    await hub.Clients.All.SendAsync("TableStatusUpdated", table);

    return Results.Ok(new
    {
        success = true,
        message = $"Order placed successfully for Table {tableNum}!",
        orderNumber = notification.OrderNumber,
        itemsCount = existingItems.Count,
        grandTotal
    });
});

// Customer views live bill & UPI QR on mobile phone
app.MapGet("/api/menu/bill/{tableNumber}", async (string tableNumber, PosDbContext db) =>
{
    var table = await db.RestaurantTables.FirstOrDefaultAsync(t => t.TableNumber == tableNumber);
    if (table == null || string.IsNullOrWhiteSpace(table.ActiveOrderJson))
    {
        return Results.Ok(new TableLiveBillResponse
        {
            TableNumber = tableNumber,
            Status = table?.Status ?? "Available",
            GrandTotal = 0m,
            IsPaid = false
        });
    }

    var items = ParseActiveOrderJson(table.ActiveOrderJson);
    var subtotal = items.Sum(i => i.Price * i.Quantity);
    var cgst = Math.Round(subtotal * 0.025m, 2);
    var sgst = Math.Round(subtotal * 0.025m, 2);
    var totalTax = cgst + sgst;
    var rawTotal = subtotal + totalTax;
    var grandTotal = Math.Round(rawTotal, MidpointRounding.AwayFromZero);
    var roundOff = grandTotal - rawTotal;

    string upiString = $"upi://pay?pa=restaurantpos@upi&pn=Royal%20Spice%20Restaurant&am={grandTotal:F2}&cu=INR&tn=Table%20{tableNumber}%20Bill";
    string qrBase64 = "";
    try
    {
        using var qrGenerator = new QRCoder.QRCodeGenerator();
        using var qrData = qrGenerator.CreateQrCode(upiString, QRCoder.QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new QRCoder.PngByteQRCode(qrData);
        byte[] qrBytes = qrCode.GetGraphic(20);
        qrBase64 = Convert.ToBase64String(qrBytes);
    }
    catch { }

    return Results.Ok(new TableLiveBillResponse
    {
        TableNumber = tableNumber,
        Status = table.Status,
        Items = items,
        Subtotal = subtotal,
        TaxRate = 5.0m,
        Cgst = cgst,
        Sgst = sgst,
        TotalTax = totalTax,
        RoundOff = roundOff,
        GrandTotal = grandTotal,
        IsPaid = string.Equals(table.LastPaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase) || string.Equals(table.LastPaymentStatus, "Success", StringComparison.OrdinalIgnoreCase),
        UpiPaymentString = upiString,
        UpiQrBase64 = qrBase64
    });
});

// Customer confirms payment -> Table marked paid and POS notified
app.MapPost("/api/menu/pay/{tableNumber}", async (string tableNumber, PosDbContext db, IHubContext<PaymentHub> hub) =>
{
    var table = await db.RestaurantTables.FirstOrDefaultAsync(t => t.TableNumber == tableNumber);
    if (table == null)
    {
        return Results.NotFound(new { success = false, message = "Table not found." });
    }

    var amount = table.CurrentBillAmount;
    table.LastPaymentStatus = "Success";
    table.Status = "Available";
    table.CurrentBillAmount = 0m;
    table.ActiveOrderJson = null;
    table.UpdatedAt = DateTime.UtcNow;

    await db.SaveChangesAsync();

    var notification = new PaymentNotificationDto
    {
        PosOrderId = $"POS-{DateTime.Now:yyyyMMddHHmmss}-{tableNumber}",
        InvoiceId = $"INV-{DateTime.Now:yyyyMMdd}-{tableNumber}",
        TableNumber = tableNumber,
        Amount = amount,
        PaidAmount = amount,
        PaymentStatus = "Success",
        TransactionId = $"UPI-{DateTime.Now:yyyyMMddHHmmss}",
        PaidAt = DateTime.UtcNow,
        Message = $"UPI Payment of ₹{amount:N2} received for Table {tableNumber} via Customer QR Scan."
    };

    await hub.Clients.All.SendAsync("PaymentReceived", notification);
    await hub.Clients.All.SendAsync("TableStatusUpdated", table);

    return Results.Ok(new
    {
        success = true,
        message = "Payment recorded successfully! Thank you for dining with us.",
        tableNumber,
        paidAmount = amount
    });
});

// ==========================================
// KITCHEN DISPLAY SYSTEM (KDS) APIS & WEB VIEW
// ==========================================

// Web KDS Interface for kitchen tablets & screens
app.MapGet("/kitchen", () =>
{
    var html = MyApi.Services.KitchenDisplayHtmlGenerator.Render();
    return Results.Content(html, "text/html", System.Text.Encoding.UTF8);
});

// Get all active kitchen orders
app.MapGet("/api/kitchen/orders", async (PosDbContext db) =>
{
    var orders = await db.KitchenOrders
        .Where(k => k.Status != "Completed")
        .OrderBy(k => k.Priority)
        .ThenBy(k => k.CreatedAt)
        .ToListAsync();

    return Results.Ok(orders.Select(k => new
    {
        k.Id,
        k.OrderNumber,
        k.TableNumber,
        k.Source,
        k.CustomerName,
        k.CustomerPhone,
        k.Notes,
        k.Status,
        k.Priority,
        Items = System.Text.Json.JsonSerializer.Deserialize<List<KitchenOrderItem>>(k.ItemsJson) ?? new(),
        k.CreatedAt,
        k.StartedCookingAt,
        k.ReadyAt,
        k.CompletedAt,
        ElapsedMinutes = Math.Max(0, (int)(DateTime.UtcNow - k.CreatedAt).TotalMinutes)
    }));
});

// Create kitchen order (called from POS checkout/KOT)
app.MapPost("/api/kitchen/orders", async (CreateKitchenOrderRequest req, PosDbContext db, IHubContext<PaymentHub> hub) =>
{
    var orderNum = string.IsNullOrWhiteSpace(req.OrderNumber) ? $"KOT-{DateTime.Now:yyyyMMddHHmmss}" : req.OrderNumber;
    var kitchenOrder = new KitchenOrder
    {
        OrderNumber = orderNum,
        TableNumber = req.TableNumber ?? "Counter",
        Source = req.Source ?? "POS",
        CustomerName = req.CustomerName,
        CustomerPhone = req.CustomerPhone,
        Notes = req.Notes,
        Status = "Pending",
        Priority = req.Priority > 0 ? req.Priority : 1,
        ItemsJson = System.Text.Json.JsonSerializer.Serialize(req.Items),
        CreatedAt = DateTime.UtcNow
    };

    db.KitchenOrders.Add(kitchenOrder);
    await db.SaveChangesAsync();

    await hub.Clients.All.SendAsync("NewKitchenOrder", kitchenOrder);

    return Results.Ok(kitchenOrder);
});

// Update kitchen order status (Pending -> Preparing -> Ready -> Completed)
app.MapPost("/api/kitchen/orders/{id:int}/status", async (int id, UpdateKitchenStatusRequest req, PosDbContext db, IHubContext<PaymentHub> hub) =>
{
    var order = await db.KitchenOrders.FindAsync(id);
    if (order == null) return Results.NotFound(new { message = "Kitchen order not found" });

    order.Status = req.Status;
    if (req.Status.Equals("Preparing", StringComparison.OrdinalIgnoreCase) && order.StartedCookingAt == null)
        order.StartedCookingAt = DateTime.UtcNow;
    else if (req.Status.Equals("Ready", StringComparison.OrdinalIgnoreCase) && order.ReadyAt == null)
        order.ReadyAt = DateTime.UtcNow;
    else if (req.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase))
        order.CompletedAt = DateTime.UtcNow;

    await db.SaveChangesAsync();

    await hub.Clients.All.SendAsync("KitchenStatusUpdated", new { order.Id, order.OrderNumber, order.TableNumber, order.Status });

    return Results.Ok(order);
});

// Toggle individual item checkmark
app.MapPost("/api/kitchen/orders/{id:int}/items/{index:int}/toggle", async (int id, int index, PosDbContext db, IHubContext<PaymentHub> hub) =>
{
    var order = await db.KitchenOrders.FindAsync(id);
    if (order == null) return Results.NotFound();

    var items = System.Text.Json.JsonSerializer.Deserialize<List<KitchenOrderItem>>(order.ItemsJson) ?? new();
    if (index >= 0 && index < items.Count)
    {
        items[index].IsDone = !items[index].IsDone;
        order.ItemsJson = System.Text.Json.JsonSerializer.Serialize(items);

        // If all items are ticked, auto mark Ready!
        if (items.All(i => i.IsDone) && order.Status != "Ready" && order.Status != "Completed")
        {
            order.Status = "Ready";
            order.ReadyAt = DateTime.UtcNow;
        }
        else if (items.Any(i => i.IsDone) && order.Status == "Pending")
        {
            order.Status = "Preparing";
            order.StartedCookingAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync();
        await hub.Clients.All.SendAsync("KitchenStatusUpdated", new { order.Id, order.OrderNumber, order.TableNumber, order.Status, items });
    }

    return Results.Ok(order);
});

// Update order priority (1 = Rush / First, 2 = Normal)
app.MapPost("/api/kitchen/orders/{id:int}/priority", async (int id, SetPriorityRequest req, PosDbContext db, IHubContext<PaymentHub> hub) =>
{
    var order = await db.KitchenOrders.FindAsync(id);
    if (order == null) return Results.NotFound();

    order.Priority = req.Priority;
    await db.SaveChangesAsync();

    await hub.Clients.All.SendAsync("KitchenPriorityUpdated", new { order.Id, order.Priority });
    return Results.Ok(order);
});

    Log.Information("RestaurantPOSApi successfully started and listening on {Url}", listenUrl);
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "RestaurantPOSApi host terminated unexpectedly.");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

public class PosDbContext : DbContext
{
    public PosDbContext(DbContextOptions<PosDbContext> options)
        : base(options) { }

    public DbSet<PosOrder> Orders => Set<PosOrder>();
    public DbSet<PosOrderItem> OrderItems => Set<PosOrderItem>();
    public DbSet<PosProduct> Products => Set<PosProduct>();
    public DbSet<PaymentRecord> PaymentRecords => Set<PaymentRecord>();
    public DbSet<RestaurantTable> RestaurantTables => Set<RestaurantTable>();
    public DbSet<KitchenOrder> KitchenOrders => Set<KitchenOrder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<KitchenOrder>()
            .HasIndex(x => x.Status);

        modelBuilder.Entity<KitchenOrder>()
            .HasIndex(x => x.Priority);

        modelBuilder.Entity<PosOrder>()
            .HasIndex(x => x.ClientOrderId)
            .IsUnique();

        modelBuilder.Entity<PosOrder>()
            .HasMany(x => x.Items)
            .WithOne()
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.Total).HasPrecision(18, 2);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.Subtotal).HasPrecision(18, 2);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.TaxRate).HasPrecision(5, 2);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.Cgst).HasPrecision(18, 2);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.Sgst).HasPrecision(18, 2);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.TotalTax).HasPrecision(18, 2);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.RoundOff).HasPrecision(18, 2);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.CustomerName).HasMaxLength(100);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.CustomerPhone).HasMaxLength(20);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.CustomerGstin).HasMaxLength(20);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.TableNumber).HasMaxLength(50);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.PaymentStatus).HasMaxLength(50);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.PaymentMethod).HasMaxLength(50);

        modelBuilder.Entity<PosOrder>()
            .Property(x => x.TransactionId).HasMaxLength(100);

        modelBuilder.Entity<PosOrderItem>()
            .Property(x => x.Price).HasPrecision(18, 2);

        modelBuilder.Entity<PaymentRecord>()
            .HasIndex(x => x.PosOrderId)
            .IsUnique();

        modelBuilder.Entity<PaymentRecord>()
            .Property(x => x.Amount).HasPrecision(18, 2);

        modelBuilder.Entity<PaymentRecord>()
            .Property(x => x.PaidAmount).HasPrecision(18, 2);

        modelBuilder.Entity<RestaurantTable>()
            .HasIndex(x => x.TableNumber)
            .IsUnique();

        modelBuilder.Entity<RestaurantTable>()
            .Property(x => x.CurrentBillAmount).HasPrecision(18, 2);
    }
}

public class PosOrder
{
    public int Id { get; set; }
    public Guid ClientOrderId { get; set; }
    public string OrderNumber { get; set; } = "";
    public DateTime OrderDate { get; set; }
    public decimal Total { get; set; }
    public decimal Subtotal { get; set; }
    public decimal TaxRate { get; set; } = 5.0m;
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal TotalTax { get; set; }
    public decimal RoundOff { get; set; }
    public bool IsGstBill { get; set; } = true;
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? CustomerGstin { get; set; }
    public int? TableId { get; set; }
    public string? TableNumber { get; set; }
    public string PaymentStatus { get; set; } = "Unpaid";
    public string PaymentMethod { get; set; } = "Cash";
    public string? TransactionId { get; set; }

    public List<PosOrderItem> Items { get; set; } = new();
}

public class PosOrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public int Quantity { get; set; }
}

public record MenuItem(int Id, string Name, decimal Price);

public class SyncOrderRequest
{
    public Guid ClientOrderId { get; set; }
    public string OrderNumber { get; set; } = "";
    public DateTime OrderDate { get; set; }
    public decimal Total { get; set; }
    public decimal Subtotal { get; set; }
    public decimal TaxRate { get; set; } = 5.0m;
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal TotalTax { get; set; }
    public decimal RoundOff { get; set; }
    public bool IsGstBill { get; set; } = true;
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? CustomerGstin { get; set; }
    public int? TableId { get; set; }
    public string? TableNumber { get; set; }
    public string PaymentStatus { get; set; } = "Unpaid";
    public string PaymentMethod { get; set; } = "Cash";
    public string? TransactionId { get; set; }
    public List<SyncOrderItem> Items { get; set; } = new();
}

public class SyncOrderItem
{
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public int Quantity { get; set; }
}

public class PosProduct
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string? ShortcutCode { get; set; }
    public string? Barcode { get; set; }
    public string Category { get; set; } = "Food";
    public decimal Price { get; set; }
    public int Stock { get; set; } = 999;
    public bool IsActive { get; set; } = true;
}

public class VerifyPaymentRequest
{
    public string PosOrderId { get; set; } = string.Empty;
    public string? TransactionId { get; set; }
}

public class SimulatePaymentRequest
{
    public string PosOrderId { get; set; } = string.Empty;
    public string? TransactionId { get; set; }
}

public class UpdateTableStatusRequest
{
    public string Status { get; set; } = "Available";
    public decimal? CurrentBillAmount { get; set; }
    public string? PaymentStatus { get; set; }
    public int? CurrentOrderId { get; set; }
    public string? ActiveOrderJson { get; set; }
}

public partial class Program
{
    public static List<PlaceOrderItemDto> ParseActiveOrderJson(string? json)
    {
        var list = new List<PlaceOrderItemDto>();
        if (string.IsNullOrWhiteSpace(json)) return list;

        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;
            
            System.Text.Json.JsonElement arrayElem;
            if (root.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                arrayElem = root;
            }
            else if (root.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                if (root.TryGetProperty("lines", out var l) || root.TryGetProperty("Lines", out l))
                    arrayElem = l;
                else if (root.TryGetProperty("items", out var it) || root.TryGetProperty("Items", out it))
                    arrayElem = it;
                else
                    return list;
            }
            else
            {
                return list;
            }

            if (arrayElem.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                foreach (var el in arrayElem.EnumerateArray())
                {
                    string name = "";
                    decimal price = 0m;
                    int qty = 1;

                    if (el.TryGetProperty("name", out var n) || el.TryGetProperty("Name", out n))
                        name = n.GetString() ?? "";
                    if (el.TryGetProperty("price", out var p) || el.TryGetProperty("Price", out p))
                        price = p.GetDecimal();
                    if (el.TryGetProperty("quantity", out var q) || el.TryGetProperty("Quantity", out q))
                        qty = q.GetInt32();

                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        list.Add(new PlaceOrderItemDto { Name = name, Price = price, Quantity = qty });
                    }
                }
            }
        }
        catch { }

        return list;
    }
}
