using Nightglass.Contracts;
using Nightglass.Server.Hubs;
using Nightglass.Server.Rooms;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<RoomOptions>(builder.Configuration.GetSection("Rooms"));
builder.Services.PostConfigure<RoomOptions>(o => o.AllowBots |= builder.Environment.IsDevelopment());
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<RoomManager>();
builder.Services.AddSingleton<RoomNotifier>();
builder.Services.AddHostedService<RoomTicker>();
builder.Services.AddSignalR(o =>
    {
        // Phones lock and sleep; give them time before the server gives up on the connection.
        o.ClientTimeoutInterval = TimeSpan.FromSeconds(60);
        o.KeepAliveInterval = TimeSpan.FromSeconds(15);
    })
    .AddJsonProtocol(o => HubSettings.Configure(o.PayloadSerializerOptions));

var app = builder.Build();

if (app.Environment.IsDevelopment()) app.UseWebAssemblyDebugging();
app.MapStaticAssets();
app.MapHub<GameHub>(HubSettings.Path);
app.MapGet("/health", () => Results.Ok("ok"));
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program;
