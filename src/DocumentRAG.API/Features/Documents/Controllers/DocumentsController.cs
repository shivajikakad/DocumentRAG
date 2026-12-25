using DocumentRAG.API.Features.Documents.Models;
using DocumentRAG.API.Features.Documents.Services;
using Microsoft.AspNetCore.Mvc;

namespace DocumentRAG.API.Controllers;

[ApiController]
[Route("api/documents")]
public class DocumentsController : ControllerBase
{
    private readonly IDocumentService _documentService;

    public DocumentsController(IDocumentService documentService)
    {
        _documentService = documentService;
    }

    [HttpPost("search")]
    public async Task<IActionResult> Search(
        [FromBody] DocumentSearchRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
            return BadRequest(new
            {
                message = "Search query is required."
            });

        if (request.Limit is < 1 or > 20)
            return BadRequest(new
            {
                message = "Limit must be between 1 and 20."
            });

        try
        {
            var results = await _documentService.SearchAsync(
                request.Query,
                request.Limit,
                request.DocumentId,
                cancellationToken);

            return Ok(results);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> Upload(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null)
            return BadRequest("Please select a PDF file.");

        try
        {
            await using var stream = file.OpenReadStream();

            var result = await _documentService.UploadAsync(
                stream,
                file.FileName,
                file.Length,
                cancellationToken);

            return CreatedAtAction(nameof(GetAll), result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        return Ok(await _documentService.GetAllAsync());
    }

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id)
    {
        var download = await _documentService.GetDownloadAsync(id);

        if (download is null)
            return NotFound();

        var (document, filePath) = download.Value;

        return PhysicalFile(
            filePath,
            "application/pdf",
            document.FileName,
            enableRangeProcessing: true);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var deleted = await _documentService.DeleteAsync(id);

        return deleted ? NoContent() : NotFound();
    }


    [HttpGet("{id:guid}/chunks")]
    public async Task<IActionResult> GetChunks(Guid id)
    {
        var documents = await _documentService.GetAllAsync();

        if (!documents.Any(d => d.Id == id))
            return NotFound(new { message = "Document not found." });

        var chunks = await _documentService.GetChunksAsync(id);

        return Ok(chunks);
    }

}
