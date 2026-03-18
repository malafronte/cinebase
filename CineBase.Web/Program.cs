var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5001);
});

var app = builder.Build();

app.UseStaticFiles();
app.UseDefaultFiles();

app.MapGet("/", () => Results.Redirect("/index.html"));

app.Run();
