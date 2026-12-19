using Microsoft.AspNetCore.Mvc;
using DocumentRAG.API.Features.Documents.Services;

namespace DocumentRAG.API.Features.Documents.Controllers;

[ApiController]
[Route("api/documents")]
public class DocumentsController : ControllerBase
{
    private readonly IDocumentService _documentService;

    public DocumentsController(IDocumentService documentService)
    {
        _documentService = documentService;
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

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var deleted = await _documentService.DeleteAsync(id);

        return deleted ? NoContent() : NotFound();
    }


    [HttpGet("{id:guid}/chunks")]
    public async Task<IActionResult> GetChunks(Guid id)
    {
        var document = await _documentService.GetAllAsync();

        if (!document.Any(x => x.Id == id))
            return NotFound();

        var chunks = await _documentService.GetChunksAsync(id);

        return Ok(chunks);
    }
}