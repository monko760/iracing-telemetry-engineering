using IRacingStudio.Core.Analysis;
using IRacingStudio.Core.Ibt;
using IRacingStudio.Core.Session;
using IRacingStudio.Core.Storage;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(builder.Configuration["Urls"] ?? "http://127.0.0.1:5177");
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals;
});

var dataRoot = builder.Configuration["DataRoot"] ?? SessionStore.DefaultRoot();
var store = new SessionStore(dataRoot);
builder.Services.AddSingleton(store);

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/favicon.ico", () => Results.NoContent());

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    product = "iRacing Studio",
    phase = 1,
    localOnly = true
}));

app.MapGet("/api/library", (SessionStore sessions) => Results.Ok(sessions.List()));

app.MapGet("/api/telemetry-folder", (SessionStore sessions) =>
{
    var folder = SessionStore.DefaultTelemetryFolder();
    return Results.Ok(new
    {
        folder,
        exists = Directory.Exists(folder),
        files = sessions.ListTelemetryFiles(folder).Select(path => new
        {
            path,
            name = Path.GetFileName(path),
            sizeBytes = new FileInfo(path).Length,
            modifiedUtc = File.GetLastWriteTimeUtc(path)
        })
    });
});

app.MapPost("/api/sessions/import-path", (ImportPathRequest request, SessionStore sessions) =>
{
    try
    {
        var imported = sessions.Import(request.Path);
        return Results.Ok(imported);
    }
    catch (Exception ex) when (ex is IbtParseException or FileNotFoundException or IOException)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapPost("/api/sessions/import-upload", async (HttpRequest request, SessionStore sessions) =>
{
    if (!request.HasFormContentType)
    {
        return Results.BadRequest(new { error = "Upload a .ibt file as multipart form data." });
    }

    var form = await request.ReadFormAsync();
    var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new { error = "No .ibt file was uploaded." });
    }

    await using var stream = file.OpenReadStream();
    using var memory = new MemoryStream();
    await stream.CopyToAsync(memory);
    try
    {
        var imported = sessions.ImportBytes(memory.ToArray(), file.FileName);
        return Results.Ok(imported);
    }
    catch (Exception ex) when (ex is IbtParseException or IOException)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapPost("/api/sessions/import-demo", (DemoImportRequest? request, SessionStore sessions) =>
{
    var kind = request?.Kind ?? "full";
    var options = kind switch
    {
        "alternate" => SyntheticIbtFactory.AlternateSetup(),
        "minimal" => SyntheticIbtFactory.MinimalChannels(),
        _ => new SyntheticSessionOptions()
    };
    var bytes = SyntheticIbtFactory.CreateSession(options);
    var name = kind switch
    {
        "alternate" => "synthetic-alternate-setup.ibt",
        "minimal" => "synthetic-minimal-channels.ibt",
        _ => "synthetic-full-session.ibt"
    };
    var imported = sessions.ImportBytes(bytes, name);
    return Results.Ok(new
    {
        session = imported,
        synthetic = true,
        note = "This session was generated from the documented .ibt layout. It is not a real iRacing recording."
    });
});

app.MapGet("/api/sessions/{id}", (string id, SessionStore sessions) =>
{
    var stored = sessions.Get(id);
    return stored == null ? Results.NotFound(new { error = "Session not found." }) : Results.Ok(stored);
});

app.MapGet("/api/sessions/{id}/analysis", (string id, int? lap, int? reference, SessionStore sessions) =>
{
    var stored = sessions.Get(id);
    if (stored == null)
    {
        return Results.NotFound(new { error = "Session not found." });
    }

    try
    {
        var analysis = SessionAnalyzer.AnalyzeFile(stored.StoredPath, lap, reference);
        return Results.Ok(analysis);
    }
    catch (IbtParseException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapGet("/api/sessions/{id}/channels", (string id, SessionStore sessions) =>
{
    var stored = sessions.Get(id);
    if (stored == null)
    {
        return Results.NotFound(new { error = "Session not found." });
    }

    var file = IbtParser.Parse(stored.StoredPath);
    return Results.Ok(file.Variables.Select(v => new
    {
        v.Name,
        v.Description,
        v.Unit,
        type = v.Type.ToString(),
        v.Count
    }));
});

app.MapGet("/api/setup/compare", (string left, string right, SessionStore sessions) =>
{
    var a = sessions.Get(left);
    var b = sessions.Get(right);
    if (a == null || b == null)
    {
        return Results.NotFound(new { error = "Both sessions must be imported before setups can be compared." });
    }

    var leftInfo = SessionInfo.FromFile(IbtParser.Parse(a.StoredPath));
    var rightInfo = SessionInfo.FromFile(IbtParser.Parse(b.StoredPath));
    return Results.Ok(new
    {
        left = new { a.Id, a.DisplayName, leftInfo.SetupName },
        right = new { b.Id, b.DisplayName, rightInfo.SetupName },
        rows = SetupComparer.Compare(leftInfo, rightInfo)
    });
});

app.MapDelete("/api/sessions/{id}", (string id, SessionStore sessions) =>
{
    sessions.Delete(id);
    return Results.Ok(new { deleted = id });
});

app.MapFallbackToFile("index.html");

app.Run();

internal sealed record ImportPathRequest(string Path);
internal sealed record DemoImportRequest(string? Kind);
