using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MvcForum.Auth;
using MvcForum.Database;
using MvcForum.Database.Entities;
using MvcForum.Forum;
using MvcForum.Reactions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// Config
builder.Services.Configure<AuthSettings>(builder.Configuration.GetSection("Auth"));

// Database
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// Auth services
builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<IUserLoggedIn, NoOpUserLoggedIn>();

// JWT Bearer — reads from Authorization header OR access_token cookie
var jwtSecret = builder.Configuration["Auth:JwtSecret"]
    ?? throw new InvalidOperationException("Auth:JwtSecret is not configured.");
var key = Encoding.UTF8.GetBytes(jwtSecret);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateIssuer = false,
            ValidateAudience = false,
            ClockSkew = TimeSpan.Zero
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                if (ctx.Request.Cookies.TryGetValue("access_token", out var cookieToken))
                    ctx.Token = cookieToken;
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddScoped<IModActionService, ModActionService>();
builder.Services.AddScoped<TimeoutCheckFilter>();
builder.Services.AddScoped<IPostService, PostService>();
builder.Services.AddScoped<IReplyService, ReplyService>();
builder.Services.AddScoped<IReactionService, ReactionService>();

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("CreatorOrAbove", policy =>
        policy.RequireAuthenticatedUser()
              .RequireClaim("role", "Creator", "Mod", "Admin"));

    options.AddPolicy("ModOrAbove", policy =>
        policy.RequireAuthenticatedUser()
              .RequireClaim("role", "Mod", "Admin"));

    options.AddPolicy("AdminOnly", policy =>
        policy.RequireAuthenticatedUser()
              .RequireClaim("role", "Admin"));
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (!db.Categories.Any())
    {
        db.Categories.AddRange(
            new Category { Name = "General",       Slug = "general",       CreatedAt = DateTime.UtcNow },
            new Category { Name = "Announcements", Slug = "announcements", CreatedAt = DateTime.UtcNow }
        );
        db.SaveChanges();
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
