using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;

using Microsoft.AspNetCore.Mvc;

using Microsoft.EntityFrameworkCore;

using ProjectHub.Web.Data;

using ProjectHub.Web.Models.Entities;

using ProjectHub.Web.Services;

using ProjectHub.Web.Infrastructure;

using System.Security.Claims;



var builder = WebApplication.CreateBuilder(args);



builder.Services.AddControllersWithViews(options =>

    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

builder.Services.AddDbContext<AppDbContext>((services, options) =>

    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))

        .AddInterceptors(services.GetRequiredService<AuditSaveChangesInterceptor>())

        .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning)));

builder.Services.AddScoped<IDashboardSummaryService, DashboardSummaryService>();

builder.Services.AddScoped<TopicMatchingService>();

builder.Services.AddHttpClient<OpenAiResponsesClient>(client => client.Timeout = TimeSpan.FromSeconds(45));

builder.Services.AddScoped<ProjectHubChatService>();

builder.Services.AddScoped<InternshipMatchingService>();

builder.Services.AddScoped<InternshipEvaluationService>();

builder.Services.AddScoped<InternshipFinalGradeService>();

builder.Services.AddScoped<SemesterEligibilityService>();

builder.Services.AddScoped<CapstoneFinalGradeService>();

builder.Services.AddScoped<DatabaseBackupService>();

builder.Services.AddScoped<IPlagiarismService, MockPlagiarismService>();

builder.Services.AddHostedService<SubmissionReminderService>();

builder.Services.AddSingleton<SmtpEmailSender>();

builder.Services.AddHostedService<NotificationEmailService>();

builder.Services.AddScoped<IAcademicQuery, AcademicQuery>();

builder.Services.AddScoped<ITopicRegistrationService, TopicRegistrationService>();

builder.Services.AddHttpContextAccessor();

builder.Services.AddSingleton<AuditSaveChangesInterceptor>();

builder.Services.AddIdentity<AppUser, AppRole>(options =>

    {

        options.User.RequireUniqueEmail = true;

        options.Password.RequiredLength = 10;

        options.Password.RequireDigit = true;

        options.Password.RequireUppercase = true;

        options.Password.RequireLowercase = true;

        options.Password.RequireNonAlphanumeric = true;

        options.Lockout.MaxFailedAccessAttempts = 5;

        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);

        options.Lockout.AllowedForNewUsers = true;

    })

    .AddEntityFrameworkStores<AppDbContext>()

    .AddDefaultTokenProviders()

    .AddErrorDescriber<VietnameseIdentityErrorDescriber>();

var googleClientId = builder.Configuration["Google:ClientId"];

var googleClientSecret = builder.Configuration["Google:ClientSecret"];

if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))

{

    builder.Services.AddAuthentication().AddGoogle(options =>

    {

        options.ClientId = googleClientId;

        options.ClientSecret = googleClientSecret;

        options.Scope.Add("email");

        options.Events.OnCreatingTicket = context =>

        {

            var verified = context.User.TryGetProperty("verified_email", out var emailVerified)

                && emailVerified.ValueKind == System.Text.Json.JsonValueKind.True;

            if (context.Principal?.Identity is ClaimsIdentity identity)

                identity.AddClaim(new Claim("email_verified", verified ? "true" : "false"));

            return Task.CompletedTask;

        };

    });

}

builder.Services.ConfigureApplicationCookie(options =>

{

    options.Cookie.Name = "ProjectHub.Auth";

    options.Cookie.HttpOnly = true;

    options.Cookie.SameSite = SameSiteMode.Lax;

    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

    options.LoginPath = "/Auth/Login";

    options.AccessDeniedPath = "/Auth/AccessDenied";

    options.SlidingExpiration = true;

    options.ExpireTimeSpan = TimeSpan.FromHours(8);

});

builder.Services.Configure<SecurityStampValidatorOptions>(options =>

    options.ValidationInterval = TimeSpan.FromMinutes(1));



var app = builder.Build();



app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto });
if (!app.Environment.IsDevelopment())

{

    app.UseExceptionHandler("/Home/Error");

    app.UseHsts();

}



app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto });
if (!app.Environment.IsDevelopment())

{

    app.UseHttpsRedirection();

}

app.UseStaticFiles();

app.UseRouting();



// Prevent browser disk/BFCache from caching protected dynamic pages

// So clicking Back after Logout forces a fresh server check and redirect

app.Use(async (context, next) =>

{

    context.Response.Headers.Append("Cache-Control", "no-cache, no-store, must-revalidate");

    context.Response.Headers.Append("Pragma", "no-cache");

    context.Response.Headers.Append("Expires", "0");

    await next();

});



app.UseAuthentication();

app.UseAuthorization();

app.UseMiddleware<AuditLogMiddleware>();



using (var scope = app.Services.CreateScope())

{

    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    await db.Database.MigrateAsync();

    await IdentitySeeder.SeedAsync(scope.ServiceProvider, app.Configuration);

    if (app.Environment.IsDevelopment())
        await DemoDataSeeder.SeedAsync(scope.ServiceProvider, app.Configuration, app.Environment);

}



app.MapControllerRoute(

    name: "areas",

    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(

    name: "default",

    pattern: "{controller=Home}/{action=Index}/{id?}");



app.Run();

