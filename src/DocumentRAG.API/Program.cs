using DocumentRAG.API.Common.Configuration;
using DocumentRAG.API.Features.Chat.Models;
using DocumentRAG.API.Features.Chat.Services;
using DocumentRAG.API.Features.Documents.Data;
using DocumentRAG.API.Features.Documents.Services;
using DocumentRAG.API.Infrastructure.AI;
using DocumentRAG.API.Infrastructure.Database;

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

builder.Services.Configure<RagOptions>(
    builder.Configuration.GetSection(RagOptions.SectionName));

builder.Services
    .AddOptions<RagOptions>()
    .Bind(builder.Configuration.GetSection(RagOptions.SectionName))
    .Validate(
        options => options.TopK >= 1 && options.TopK <= 20,
        "Rag:TopK must be between 1 and 20.")
    .Validate(
        options => options.MaxDistance >= 0 &&
                   options.MaxDistance <= 2,
        "Rag:MaxDistance must be between 0 and 2.")
    .ValidateOnStart();

builder.Services.AddHttpClient<
    IEmbeddingService,
    GeminiEmbeddingService>();

builder.Services.AddSingleton<
    ISqliteConnectionFactory,
    SqliteConnectionFactory>();
builder.Services.AddScoped<IVectorStore, SqliteVectorStore>();
builder.Services.AddHttpClient<IGeminiChatService, GeminiChatService>();
builder.Services.AddScoped<IRagService, RagService>();



var app = builder.Build();



using (var scope = app.Services.CreateScope())
{
    var store = scope.ServiceProvider.GetRequiredService<DocumentStore>();
    await store.InitializeAsync();

    var connectionFactory =
        new SqliteConnectionFactory(store.ConnectionString);

    var vecVersion =
        await SqliteVecDiagnostics.GetVersionAsync(
            connectionFactory);

    app.Logger.LogInformation(
        "SQLite vector extension loaded: {Version}",
        vecVersion);

    var hasDocumentChunksTable =
        await SqliteVecDiagnostics.HasDocumentChunksTableAsync(
            connectionFactory);

    app.Logger.LogInformation(
        "SQLite vec_document_chunks table exists: {Exists}",
        hasDocumentChunksTable);
}

app.UseCors("Angular");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    //using var scope = app.Services.CreateScope();

    //var vectorStore = scope.ServiceProvider
    //    .GetRequiredService<IVectorStore>();

    //var documentId = Guid.NewGuid();
    //var chunk1 = Guid.NewGuid();
    //var chunk2 = Guid.NewGuid();

    //var vector1 = new float[768];
    //vector1[0] = 1f;

    //var vector2 = new float[768];
    //vector2[1] = 1f;

    //try
    //{
    //    await vectorStore.UpsertAsync(
    //        chunk1, documentId, vector1);

    //    await vectorStore.UpsertAsync(
    //        chunk2, documentId, vector2);

    //    var results = await vectorStore.SearchAsync(
    //        vector1,
    //        limit: 2,
    //        documentId: documentId);

    //    foreach (var result in results)
    //    {
    //        app.Logger.LogInformation(
    //            "Chunk: {ChunkId}, Distance: {Distance}",
    //            result.ChunkId,
    //            result.Distance);
    //    }

    //    if (results.Count != 2 ||
    //        results[0].ChunkId != chunk1 ||
    //        results[0].Distance > 0.0001)
    //    {
    //        throw new InvalidOperationException(
    //            "SQLite vector search verification failed.");
    //    }

    //    app.Logger.LogInformation(
    //        "SQLite vector insertion and search passed.");
    //}
    //finally
    //{
    //    await vectorStore.DeleteDocumentAsync(documentId);
    //}


    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();



