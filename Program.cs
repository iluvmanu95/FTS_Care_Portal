using FTS_Care_Portal.Views;
using FTS_Care_Portal.Data;
using FTS_Care_Portal.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Radzen;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddControllersWithViews();
builder.Services.AddRadzenComponents();
builder.Services.AddCascadingAuthenticationState();
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddDataProtection();
    builder.Services.Configure<KeyManagementOptions>(options =>
        options.XmlRepository = new DevelopmentKeyRepository());
}
builder.Services.AddAuthentication("Portal").AddCookie("Portal", options =>
{
    options.LoginPath = "/login";
    options.AccessDeniedPath = "/access-denied";
    options.Cookie.Name = "FTS.Portal";
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.ExpireTimeSpan = TimeSpan.FromHours(12);
    options.Events.OnValidatePrincipal = context =>
    {
        var auth = context.HttpContext.RequestServices.GetRequiredService<AuthService>();
        if (context.Principal is null || auth.Current(context.Principal, false) is null)
            context.RejectPrincipal();
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PortalStore>();
builder.Services.AddSingleton<AuthService>();
builder.Services.AddSingleton<EmailService>();
builder.Services.AddScoped<PortalService>();
builder.Services.AddScoped<TicketService>();
builder.Services.AddScoped<ReviewService>();
builder.Services.AddScoped<NoticeService>();
builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<UserService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapControllers();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
