using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using DmsSharePointApi.DTOs;
using DmsSharePointApi.Services;
using Microsoft.AspNetCore.Http;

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
        public async Task<ActionResult<ApiResponse<List<DriveDto>>>> GetLibraries()
        {
            var libs = await _service.ListLibrariesAsync();
            return Ok(ApiResponse<List<DriveDto>>.Ok(libs));
        }

        // POST: api/sharepoint/libraries
        [HttpPost("libraries")]
        public async Task<ActionResult<ApiResponse<DriveDto>>> CreateLibrary([FromBody] CreateLibraryRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.Name))
                return BadRequest(ApiResponse<DriveDto>.Fail("Library name is required."));

            var library = await _service.CreateLibraryAsync(request.Name.Trim());
            return Ok(ApiResponse<DriveDto>.Ok(library, "Library created successfully."));
        }

        // PATCH: api/sharepoint/libraries/{driveId}/rename
        [HttpPatch("libraries/{driveId}/rename")]
        public async Task<ActionResult<ApiResponse<DriveDto>>> RenameLibrary(string driveId, [FromBody] RenameItemRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.NewName))
                return BadRequest(ApiResponse<DriveDto>.Fail("A new name is required."));

            var library = await _service.RenameLibraryAsync(driveId, request.NewName.Trim());
            return Ok(ApiResponse<DriveDto>.Ok(library, "Library renamed successfully."));
        }

        // DELETE: api/sharepoint/libraries/{driveId}
        [HttpDelete("libraries/{driveId}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteLibrary(string driveId)
        {
            await _service.DeleteLibraryAsync(driveId);
            return Ok(ApiResponse<object>.Ok(null, "Library deleted successfully."));
        }

        // GET: api/sharepoint/libraries/{driveId}/contents
        [HttpGet("libraries/{driveId}/contents")]
        public async Task<ActionResult<ApiResponse<List<SpItemDto>>>> GetLibraryContents(string driveId, [FromQuery] bool recursive = false)
        {
            var items = await _service.ListDriveRootChildrenAsync(driveId, recursive);
            return Ok(ApiResponse<List<SpItemDto>>.Ok(items));
        }

        // GET: api/sharepoint/libraries/{driveId}/folders/{folderId}/contents
        [HttpGet("libraries/{driveId}/folders/{folderId}/contents")]
        public async Task<ActionResult<ApiResponse<List<SpItemDto>>>> GetFolderContents(string driveId, string folderId, [FromQuery] bool recursive = false)
        {
            var items = await _service.ListChildrenByItemIdAsync(driveId, folderId, recursive);
            return Ok(ApiResponse<List<SpItemDto>>.Ok(items));
        }

        // POST: api/sharepoint/libraries/{driveId}/folders
        [HttpPost("libraries/{driveId}/folders")]
        public async Task<ActionResult<ApiResponse<SpItemDto>>> CreateFolder(string driveId, [FromBody] CreateFolderRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.Name))
                return BadRequest(ApiResponse<SpItemDto>.Fail("Folder name is required."));

            var folder = await _service.CreateFolderAsync(driveId, null, request.Name.Trim());
            return Ok(ApiResponse<SpItemDto>.Ok(folder, "Folder created successfully."));
        }

        // POST: api/sharepoint/libraries/{driveId}/folders/{folderId}/folders
        [HttpPost("libraries/{driveId}/folders/{folderId}/folders")]
        public async Task<ActionResult<ApiResponse<SpItemDto>>> CreateSubFolder(string driveId, string folderId, [FromBody] CreateFolderRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.Name))
                return BadRequest(ApiResponse<SpItemDto>.Fail("Folder name is required."));

            var folder = await _service.CreateFolderAsync(driveId, folderId, request.Name.Trim());
            return Ok(ApiResponse<SpItemDto>.Ok(folder, "Folder created successfully."));
        }

        // GET: api/sharepoint/libraries/{driveId}/files/{fileId}/preview
        [HttpGet("libraries/{driveId}/files/{fileId}/preview")]
        public async Task<ActionResult<ApiResponse<object>>> GetFilePreview(string driveId, string fileId)
        {
            try
            {
                var previewUrl = await _service.GetFilePreviewUrlAsync(driveId, fileId);
                return Ok(ApiResponse<object>.Ok(new { previewUrl }));
            }
            catch (System.Exception ex)
            {
                return StatusCode(500, ApiResponse<object>.Fail(ex.Message));
            }
        }

        // POST: api/sharepoint/libraries/{driveId}/upload
        [HttpPost("libraries/{driveId}/upload")]
        public async Task<ActionResult<ApiResponse<SpItemDto>>> UploadToRoot(string driveId, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(ApiResponse<SpItemDto>.Fail("No file was uploaded."));

            using (var stream = file.OpenReadStream())
            {
                var result = await _service.UploadFileAsync(driveId, null, file.FileName, stream);
                return Ok(ApiResponse<SpItemDto>.Ok(result, "File uploaded successfully."));
            }
        }

        // POST: api/sharepoint/libraries/{driveId}/folders/{folderId}/upload
        [HttpPost("libraries/{driveId}/folders/{folderId}/upload")]
        public async Task<ActionResult<ApiResponse<SpItemDto>>> UploadToFolder(string driveId, string folderId, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(ApiResponse<SpItemDto>.Fail("No file was uploaded."));

            using (var stream = file.OpenReadStream())
            {
                var result = await _service.UploadFileAsync(driveId, folderId, file.FileName, stream);
                return Ok(ApiResponse<SpItemDto>.Ok(result, "File uploaded successfully."));
            }
        }

        // PATCH: api/sharepoint/libraries/{driveId}/items/{itemId}/rename
        [HttpPatch("libraries/{driveId}/items/{itemId}/rename")]
        public async Task<ActionResult<ApiResponse<SpItemDto>>> RenameItem(string driveId, string itemId, [FromBody] RenameItemRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.NewName))
                return BadRequest(ApiResponse<SpItemDto>.Fail("A new name is required."));

            var item = await _service.RenameItemAsync(driveId, itemId, request.NewName.Trim());
            return Ok(ApiResponse<SpItemDto>.Ok(item, "Item renamed successfully."));
        }

        // DELETE: api/sharepoint/libraries/{driveId}/items/{itemId}
        [HttpDelete("libraries/{driveId}/items/{itemId}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteItem(string driveId, string itemId)
        {
            await _service.DeleteItemAsync(driveId, itemId);
            return Ok(ApiResponse<object>.Ok(null, "Item deleted successfully."));
        }
    }
}
