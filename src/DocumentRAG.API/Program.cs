using DocumentRAG.API.Common.Configuration;
using DocumentRAG.API.Features.Documents.Data;
using DocumentRAG.API.Features.Documents.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();
builder.Services.AddSingleton<ITextChunker, TextChunker>();
builder.Services.AddSingleton<DocumentStore>();
builder.Services.AddScoped<IDocumentService, DocumentService>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Angular", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});
builder.Services.Configure<GeminiOptions>(
    builder.Configuration.GetSection("Gemini"));

builder.Services.AddHttpClient<
    IEmbeddingService,
    GeminiEmbeddingService>();

var app = builder.Build();

var extensionPath = Path.Combine(
    AppContext.BaseDirectory,
    "Native",
    "sqlite-vec",
    "vec0.dll");

using (var scope = app.Services.CreateScope())
{
    var store = scope.ServiceProvider.GetRequiredService<DocumentStore>();
    await store.InitializeAsync();

    var vecVersion =
        await SqliteVecDiagnostics.GetVersionAsync(
            store.ConnectionString,
            extensionPath);

    app.Logger.LogInformation(
        "SQLite vector extension loaded: {Version}",
        vecVersion);

    var hasDocumentChunksTable =
        await SqliteVecDiagnostics.HasDocumentChunksTableAsync(
            store.ConnectionString);

    app.Logger.LogInformation(
        "SQLite vec_document_chunks table exists: {Exists}",
        hasDocumentChunksTable);
}

app.UseCors("Angular");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();



