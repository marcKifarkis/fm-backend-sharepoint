using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using DmsSharePointApi.Models;
using DmsSharePointApi.Services;

namespace DmsSharePointApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SharePointController : ControllerBase
    {
        private readonly GraphSharePointService _service;

        public SharePointController(GraphSharePointService service)
        {
            _service = service;
        }

        // GET: api/sharepoint/libraries
        [HttpGet("libraries")]
        public async Task<ActionResult<List<DriveDto>>> GetLibraries()
        {
            var libs = await _service.ListLibrariesAsync();
            return Ok(libs);
        }

        // GET: api/sharepoint/libraries/{driveId}/contents
        [HttpGet("libraries/{driveId}/contents")]
        public async Task<ActionResult<List<SpItemDto>>> GetLibraryContents(string driveId, [FromQuery] bool recursive = false)
        {
            var items = await _service.ListDriveRootChildrenAsync(driveId, recursive);
            return Ok(items);
        }

        // GET: api/sharepoint/libraries/{driveId}/folders/{folderId}/contents
        [HttpGet("libraries/{driveId}/folders/{folderId}/contents")]
        public async Task<ActionResult<List<SpItemDto>>> GetFolderContents(string driveId, string folderId, [FromQuery] bool recursive = false)
        {
            var items = await _service.ListChildrenByItemIdAsync(driveId, folderId, recursive);
            return Ok(items);
        }

        // GET: api/sharepoint/libraries/{driveId}/files/{fileId}/preview
        [HttpGet("libraries/{driveId}/files/{fileId}/preview")]
        public async Task<ActionResult<object>> GetFilePreview(string driveId, string fileId)
        {
            try
            {
                var previewUrl = await _service.GetFilePreviewUrlAsync(driveId, fileId);
                return Ok(new { previewUrl });
            }
            catch (System.Exception ex)
            {
                return StatusCode(500, new { message = ex.Message });
            }
        }

        // POST: api/sharepoint/libraries/{driveId}/upload
        [HttpPost("libraries/{driveId}/upload")]
        public async Task<ActionResult<SpItemDto>> UploadToRoot(string driveId, Microsoft.AspNetCore.Http.IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("No file was uploaded.");

            using (var stream = file.OpenReadStream())
            {
                var result = await _service.UploadFileAsync(driveId, null, file.FileName, stream);
                return Ok(result);
            }
        }

        // POST: api/sharepoint/libraries/{driveId}/folders/{folderId}/upload
        [HttpPost("libraries/{driveId}/folders/{folderId}/upload")]
        public async Task<ActionResult<SpItemDto>> UploadToFolder(string driveId, string folderId, Microsoft.AspNetCore.Http.IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("No file was uploaded.");

            using (var stream = file.OpenReadStream())
            {
                var result = await _service.UploadFileAsync(driveId, folderId, file.FileName, stream);
                return Ok(result);
            }
        }
    }
}
