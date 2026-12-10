using Biblioteca.Api;
using Biblioteca.Data;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Microsoft.Extensions.AI;
using OllamaSharp;
using Microsoft.Extensions.ML;
using Biblioteca.Models;
using Biblioteca.Services;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("LibraryContext") ?? throw new InvalidOperationException("Connection string 'LibraryContext' not found.");

builder.Services.AddDbContext<LibraryContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddValidation();
builder.Services.AddOpenApi();

IChatClient chat = new OllamaApiClient(new Uri("http://localhost:11434"), "llama3.2");
builder.Services.AddChatClient(chat);
builder.Services
    .AddPredictionEnginePool<BookRating, BookRatingPrediction>()
    .FromFile(modelName: "BookRecommender",
              filePath: "MLModels/BookRecommender.zip",
              watchForChanges: true);
// Add services to the container.
builder.Services
    .AddPredictionEnginePool<BookText, GenrePrediction>()
    .FromFile(modelName: "GenreClassifier",
              filePath: "MLModels/GenreClassifier.zip",
              watchForChanges: true);
builder.Services.AddScoped<RecommenderTrainer>();
builder.Services.AddGrpc();
builder.Services.AddScoped<RecommendationService>();
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithToolsFromAssembly();

builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(
    new OllamaApiClient(new Uri("http://localhost:11434"), "embeddinggemma"));
builder.Services.AddSingleton<DocumentIndex>();


builder.Services.AddKeyedSingleton<IChatClient>("ollama",
    new OllamaApiClient(new Uri("http://localhost:11434"), "llama3.2"));

builder.Services.AddControllersWithViews();

var app = builder.Build();
app.MapLibraryApi();
app.MapGrpcService<RecommenderGrpcService>();
app.MapMcp("/mcp");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}


app.MapPost("/api/v2/books/{id:int}/pitch", async (int id, LibraryContext db, IChatClient ai) =>
{
    var b = await db.Book.Include(x => x.Author).Include(x => x.Genre)
                         .FirstOrDefaultAsync(x => x.ID == id);
    if (b is null) return Results.NotFound();

    List<ChatMessage> messages =
    [
        new(ChatRole.System, "Ești bibliotecar. Răspunde în română, în cel mult 2 propoziții."),
        new(ChatRole.User, $"Recomandă '{b.Title}' de {b.Author?.FullName} " +
                           $"({b.Genre?.Name}). Descriere: {b.Description}")
    ];
    ChatResponse r = await ai.GetResponseAsync(messages);
    return Results.Ok(new { b.Title, Pitch = r.Text });
});


app.MapGet("/api/v2/ask", async (string q, IChatClient ai) =>
    (await ai.GetResponseAsync(q)).Text);

const int PragEvaluari = 3;

app.MapGet("/api/v2/readers/{id:int}/recommendations",
    async (int id, int? top, LibraryContext db,
           PredictionEnginePool<BookRating, BookRatingPrediction> pool) =>
    {
        var n = Math.Clamp(top ?? 5, 1, 20);


        var rated = await db.Rating.Where(r => r.ReaderId == id)
            .Select(r => r.BookID).ToListAsync();

        var candidates = await db.Book.AsNoTracking()
            .Where(b => !rated.Contains(b.ID))
            .Select(b => new { b.ID, b.Title }).ToListAsync();


        if (rated.Count >= PragEvaluari)
        {
            var recs = candidates
                .Select(b => new RecommendationDto(b.ID, b.Title,
                    pool.Predict("BookRecommender",
                        new BookRating { UserId = id, BookId = b.ID }).Score, false))
                .Where(r => !float.IsNaN(r.Score))
                .OrderByDescending(r => r.Score)
                .Take(n).ToList();

            if (recs.Count > 0)
                return TypedResults.Ok(new RecommendationResponse(id, rated.Count, PragEvaluari,
                    "MatrixFactorization (recomandări personale)", recs));
        }

        
        var counts = await db.Rating
            .GroupBy(r => r.BookID)
            .Select(g => new { BookID = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BookID, x => x.Count);

        var popular = candidates
            .OrderByDescending(b => counts.GetValueOrDefault(b.ID))
            .ThenBy(b => b.ID)
            .Take(n)
            .Select(b => new RecommendationDto(b.ID, b.Title, counts.GetValueOrDefault(b.ID), true))
            .ToList();

        var method = rated.Count < PragEvaluari
            ? $"R1 – cele mai populare (cititorul are {rated.Count} evaluări, sub pragul de {PragEvaluari})"
            : "R1 – cele mai populare (modelul nu cunoaște încă acest cititor)";

        return TypedResults.Ok(new RecommendationResponse(id, rated.Count, PragEvaluari, method, popular));
    })
.WithTags("Recomandări");


using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
    db.Database.Migrate();
    LibrarySeed.Seed(db);
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
    var index = app.Services.GetRequiredService<DocumentIndex>();
    await index.BuildAsync(db, Path.Combine(app.Environment.ContentRootPath, "Docs", "regulament.md"));
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "start",
    pattern: "start",
    defaults: new { controller = "Home", action = "Index" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();