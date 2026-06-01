using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Vertigo.Data;
using Vertigo.Models;
using Vertigo.Services;

var builder = WebApplication.CreateBuilder(args);

// ── Services ──────────────────────────────────────────────────────────────────
builder.Services.AddControllersWithViews();
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// --- TES SERVICES ET ARCHITECTURE TECHNIQUE ---
builder.Services.AddScoped<FileService>();
builder.Services.AddScoped<Service>();
builder.Services.AddScoped<IVertigoApiClient, VertigoApiClient>();
builder.Services.AddScoped<INotificationService, NotificationService>();

// Ton Worker en arrière-plan pour gérer les abonnements Vertigo
builder.Services.AddHostedService<Vertigo.BackgroundServices.SubscriptionWorker>();

// --- TON SYSTÈME DE SÉCURITÉ BÉTON (Validation dynamique du Cookie & Rôles) ---
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.ExpireTimeSpan = TimeSpan.FromDays(14);
        options.SlidingExpiration = true;

        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var userIdClaim = context.Principal?.FindFirst(ClaimTypes.NameIdentifier);
                if (userIdClaim == null) return;

                if (!int.TryParse(userIdClaim.Value, out int userId)) return;

                using (var scope = context.HttpContext.RequestServices.CreateScope())
                {
                    var dbContext = scope.ServiceProvider.GetRequiredService<VertigoContext>();

                    var user = await dbContext.Utilisateur
                        .AsNoTracking()
                        .FirstOrDefaultAsync(u => u.ID == userId);

                    if (user == null)
                    {
                        context.RejectPrincipal();
                        return;
                    }

                    var currentRoleClaim = context.Principal.FindFirst(ClaimTypes.Role);
                    if (currentRoleClaim == null || currentRoleClaim.Value != user.Role)
                    {
                        if (context.Principal.Identity is ClaimsIdentity identity)
                        {
                            if (currentRoleClaim != null) identity.RemoveClaim(currentRoleClaim);
                            identity.AddClaim(new Claim(ClaimTypes.Role, user.Role));

                            context.ShouldRenew = true;
                        }
                    }
                }
            }
        };
    });

builder.Services.AddDbContext<VertigoContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Configuration CORS pour autoriser l'application React (Localhost)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReactApp",
        policy => policy
            .SetIsOriginAllowed(origin =>
            {
                if (string.IsNullOrEmpty(origin)) return false;
                var uri = new Uri(origin);
                return uri.Host == "localhost" || uri.Host == "127.0.0.1";
            })
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials());
});

var app = builder.Build();

// ── Middleware pipeline ───────────────────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors("AllowReactApp");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllers();

// ── Initialisation de la Base, Migrations et Seed Data ───────────────────────
using (var scope = app.Services.CreateScope())
{
    var ctx = scope.ServiceProvider.GetRequiredService<VertigoContext>();

    // Force la création et l'application des tables manquantes (comme Favorite) au lancement
    await ctx.Database.MigrateAsync();

    // Injection des données de test (Admin, Gérant, Restos d'Oran...)
    await SeedData.EnsureSeededAsync(ctx);
}

app.Run();