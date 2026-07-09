using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Graph;
using DmsSharePointApi.DTOs;

namespace DmsSharePointApi.Services
{
    public class GraphSharePointService
    {
        private static readonly string DocumentLibraryWebPartType = "f92bf067-bc19-489e-a556-7fe95f508720";

        private readonly GraphServiceClient _graphClient;
        private readonly ClientSecretCredential _credential;
        private readonly HttpClient _httpClient;
        private readonly IMemoryCache _cache;
        private readonly ILogger<GraphSharePointService> _logger;
        private readonly string _host;
        private readonly string _sitePath;
        private readonly string _fmHomePage;
        private readonly SemaphoreSlim _librariesCacheLock = new(1, 1);
        private int _contentsCacheVersion;
        private const string LibrariesCacheKey = "sharepoint:libraries";

        public GraphSharePointService(IConfiguration configuration, IMemoryCache cache, ILogger<GraphSharePointService> logger)
        {
            _cache = cache;
            _logger = logger;
            var tenantId = configuration["AzureAd:TenantId"]!;
            var clientId = configuration["AzureAd:ClientId"]!;
            var clientSecret = configuration["AzureAd:ClientSecret"]!;

            _host = configuration["SharePoint:Host"] ?? "";
            _sitePath = configuration["SharePoint:SitePath"] ?? "/sites/DMS";
            _fmHomePage = configuration["SharePoint:FmHomePage"] ?? "FM-Home-Page.aspx";

            _credential = new ClientSecretCredential(tenantId, clientId, clientSecret);
            _httpClient = new HttpClient();

            _graphClient = new GraphServiceClient(new DelegateAuthenticationProvider(async (requestMessage) =>
            {
                var token = await _credential.GetTokenAsync(new TokenRequestContext(new[] { "https://graph.microsoft.com/.default" }), CancellationToken.None);
                requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
            }));
        }

        private async Task<string> GetAccessTokenAsync()
        {
            var token = await _credential.GetTokenAsync(
                new TokenRequestContext(new[] { "https://graph.microsoft.com/.default" }),
                CancellationToken.None);
            return token.Token;
        }

        private async Task<JsonDocument> GetGraphJsonAsync(string relativeUrl)
        {
            var token = await GetAccessTokenAsync();
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://graph.microsoft.com/v1.0{relativeUrl}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync();
            return JsonDocument.Parse(json);
        }

        private async Task<Site?> GetSiteAsync()
        {
            var siteKey = $"{_host}:{_sitePath}";
            return await _graphClient.Sites[siteKey].Request().GetAsync();
        }

        private async Task<string> GetFmHomePageIdAsync(string siteId)
        {
            var nextUrl = $"/sites/{siteId}/pages";
            while (!string.IsNullOrEmpty(nextUrl))
            {
                using var doc = await GetGraphJsonAsync(nextUrl);
                if (doc.RootElement.TryGetProperty("value", out var pages))
                {
                    foreach (var page in pages.EnumerateArray())
                    {
                        var name = page.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
                        var webUrl = page.TryGetProperty("webUrl", out var webUrlProp) ? webUrlProp.GetString() : null;
                        var id = page.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;

                        if (string.IsNullOrEmpty(id))
                            continue;

                        if (string.Equals(name, _fmHomePage, StringComparison.OrdinalIgnoreCase)
                            || (!string.IsNullOrEmpty(webUrl) && webUrl.Contains("/SitePages/FM-Home-Page.aspx", StringComparison.OrdinalIgnoreCase)))
                        {
                            return id;
                        }
                    }
                }

                nextUrl = doc.RootElement.TryGetProperty("@odata.nextLink", out var nextLink)
                    ? new Uri(nextLink.GetString()!).PathAndQuery.Replace("/v1.0", "")
                    : null;
            }

            throw new InvalidOperationException($"FM home page '{_fmHomePage}' was not found on site '{_sitePath}'.");
        }

        private async Task<List<string>> GetDocumentLibraryListIdsFromPageAsync(string siteId, string pageId)
        {
            var encodedPageId = Uri.EscapeDataString(pageId);
            var relativeUrl = $"/sites/{siteId}/pages/{encodedPageId}/microsoft.graph.sitePage/webparts";
            using var doc = await GetGraphJsonAsync(relativeUrl);

            var listIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!doc.RootElement.TryGetProperty("value", out var webParts))
                return listIds.ToList();

            foreach (var webPart in webParts.EnumerateArray())
            {
                var odataType = webPart.TryGetProperty("@odata.type", out var typeProp) ? typeProp.GetString() : null;
                if (odataType == null || !odataType.Contains("standardWebPart", StringComparison.OrdinalIgnoreCase))
                    continue;

                var webPartType = webPart.TryGetProperty("webPartType", out var webPartTypeProp)
                    ? webPartTypeProp.GetString()
                    : null;

                if (!webPart.TryGetProperty("data", out var data)
                    || !data.TryGetProperty("properties", out var properties))
                {
                    continue;
                }

                var isDocumentLibrary = properties.TryGetProperty("isDocumentLibrary", out var isDocLibProp)
                    && (isDocLibProp.ValueKind == JsonValueKind.True
                        || (isDocLibProp.ValueKind == JsonValueKind.String
                            && string.Equals(isDocLibProp.GetString(), "true", StringComparison.OrdinalIgnoreCase)));

                var hasListReference = TryGetListId(properties, out var listId);
                if (string.IsNullOrEmpty(listId))
                    continue;

                if (isDocumentLibrary
                    || string.Equals(webPartType, DocumentLibraryWebPartType, StringComparison.OrdinalIgnoreCase))
                {
                    listIds.Add(listId);
                }
            }

            return listIds.ToList();
        }

        private static bool TryGetListId(JsonElement properties, out string? listId)
        {
            foreach (var property in properties.EnumerateObject())
            {
                if (!property.Name.Equals("selectedListId", StringComparison.OrdinalIgnoreCase)
                    && !property.Name.Equals("listid", StringComparison.OrdinalIgnoreCase)
                    && !property.Name.Equals("listId", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                listId = property.Value.ValueKind == JsonValueKind.String
                    ? property.Value.GetString()
                    : null;

                if (!string.IsNullOrWhiteSpace(listId))
                    return true;
            }

            listId = null;
            return false;
        }

        public async Task<List<DriveDto>> ListLibrariesAsync()
        {
            if (_cache.TryGetValue(LibrariesCacheKey, out List<DriveDto>? cachedLibraries))
            {
                _logger.LogInformation("SharePoint libraries returned from cache. Count: {Count}", cachedLibraries!.Count);
                return cachedLibraries!;
            }

            await _librariesCacheLock.WaitAsync();
            try
            {
                if (_cache.TryGetValue(LibrariesCacheKey, out cachedLibraries))
                {
                    _logger.LogInformation("SharePoint libraries returned from cache after lock. Count: {Count}", cachedLibraries!.Count);
                    return cachedLibraries!;
                }

                var startedAt = System.Diagnostics.Stopwatch.StartNew();
                var libraries = await LoadLibrariesAsync();
                _cache.Set(LibrariesCacheKey, libraries, TimeSpan.FromHours(1));
                _logger.LogInformation(
                    "SharePoint libraries loaded from Graph in {ElapsedMs} ms. Count: {Count}",
                    startedAt.ElapsedMilliseconds,
                    libraries.Count);
                return libraries;
            }
            finally
            {
                _librariesCacheLock.Release();
            }
        }

        private async Task<List<DriveDto>> LoadLibrariesAsync()
        {
            var site = await GetSiteAsync();
            if (site?.Id == null)
                return new List<DriveDto>();

            var pageId = await GetFmHomePageIdAsync(site.Id);
            var listIds = await GetDocumentLibraryListIdsFromPageAsync(site.Id, pageId);
            if (listIds.Count == 0)
                return new List<DriveDto>();

            var result = new List<DriveDto>();
            foreach (var listId in listIds)
            {
                try
                {
                    var drive = await _graphClient.Sites[site.Id].Lists[listId].Drive.Request().GetAsync();
                    if (drive?.Id == null)
                        continue;

                    result.Add(new DriveDto
                    {
                        Id = drive.Id,
                        Name = drive.Name,
                        DriveType = drive.DriveType?.ToString(),
                        ListId = listId
                    });
                }
                catch
                {
                    // Skip web parts that reference lists the app cannot resolve.
                }
            }

            return result
                .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public async Task<List<SpItemDto>> ListDriveRootChildrenAsync(string driveId, bool recursive = false)
        {
            var cacheKey = BuildContentsCacheKey(driveId, null, recursive);
            if (!recursive && _cache.TryGetValue(cacheKey, out List<SpItemDto>? cachedItems))
            {
                _logger.LogInformation("SharePoint root contents returned from cache. DriveId: {DriveId}, Count: {Count}", driveId, cachedItems!.Count);
                return cachedItems!;
            }

            var startedAt = System.Diagnostics.Stopwatch.StartNew();
            var result = new List<SpItemDto>();
            var page = await _graphClient.Drives[driveId].Root.Children.Request().Top(200).GetAsync();
            await ProcessChildrenPage(driveId, page, result, recursive);
            if (!recursive)
            {
                _cache.Set(cacheKey, result, TimeSpan.FromMinutes(2));
            }
            _logger.LogInformation(
                "SharePoint root contents loaded from Graph in {ElapsedMs} ms. DriveId: {DriveId}, Recursive: {Recursive}, Count: {Count}",
                startedAt.ElapsedMilliseconds,
                driveId,
                recursive,
                result.Count);
            return result;
        }

        public async Task<List<SpItemDto>> ListChildrenByItemIdAsync(string driveId, string itemId, bool recursive = false)
        {
            var cacheKey = BuildContentsCacheKey(driveId, itemId, recursive);
            if (!recursive && _cache.TryGetValue(cacheKey, out List<SpItemDto>? cachedItems))
            {
                _logger.LogInformation("SharePoint folder contents returned from cache. DriveId: {DriveId}, FolderId: {FolderId}, Count: {Count}", driveId, itemId, cachedItems!.Count);
                return cachedItems!;
            }

            var startedAt = System.Diagnostics.Stopwatch.StartNew();
            var result = new List<SpItemDto>();
            var page = await _graphClient.Drives[driveId].Items[itemId].Children.Request().Top(200).GetAsync();
            await ProcessChildrenPage(driveId, page, result, recursive);
            if (!recursive)
            {
                _cache.Set(cacheKey, result, TimeSpan.FromMinutes(2));
            }
            _logger.LogInformation(
                "SharePoint folder contents loaded from Graph in {ElapsedMs} ms. DriveId: {DriveId}, FolderId: {FolderId}, Recursive: {Recursive}, Count: {Count}",
                startedAt.ElapsedMilliseconds,
                driveId,
                itemId,
                recursive,
                result.Count);
            return result;
        }

        private async Task ProcessChildrenPage(string driveId, IDriveItemChildrenCollectionPage? page, List<SpItemDto> accumulator, bool recursive)
        {
            while (page != null)
            {
                foreach (var item in page.CurrentPage)
                {
                    var dto = new SpItemDto
                    {
                        Id = item.Id,
                        Name = item.Name,
                        WebUrl = item.WebUrl,
                        IsFolder = item.Folder != null,
                        Size = item.Size,
                        CreatedDateTime = item.CreatedDateTime,
                        LastModifiedDateTime = item.LastModifiedDateTime,
                        ParentReference = item.ParentReference?.Id,
                        Extension = item.Folder != null ? "folder" : System.IO.Path.GetExtension(item.Name)?.TrimStart('.')
                    };

                    accumulator.Add(dto);

                    if (recursive && item.Folder != null)
                    {
                        var childPage = await _graphClient.Drives[driveId].Items[item.Id].Children.Request().Top(200).GetAsync();
                        await ProcessChildrenPage(driveId, childPage, accumulator, true);
                    }
                }

                if (page.NextPageRequest != null)
                    page = await page.NextPageRequest.GetAsync();
                else
                    page = null;
            }
        }

        public async Task<string> GetFilePreviewUrlAsync(string driveId, string itemId)
        {
            var previewInfo = await _graphClient.Drives[driveId].Items[itemId]
                .Preview()
                .Request()
                .PostAsync();

            if (string.IsNullOrEmpty(previewInfo.GetUrl))
            {
                throw new InvalidOperationException("Unable to get preview URL for the requested file.");
            }

            return previewInfo.GetUrl;
        }

        public async Task<DriveDto> CreateLibraryAsync(string name)
        {
            var site = await GetSiteAsync();
            if (site?.Id == null)
                throw new InvalidOperationException("Unable to resolve the SharePoint site.");

            var createdList = await _graphClient.Sites[site.Id].Lists.Request().AddAsync(new Microsoft.Graph.List
            {
                DisplayName = name
            });
            var drive = await _graphClient.Sites[site.Id].Lists[createdList.Id].Drive.Request().GetAsync();
            _cache.Remove(LibrariesCacheKey);

            return new DriveDto
            {
                Id = drive.Id,
                Name = drive.Name,
                DriveType = drive.DriveType?.ToString(),
                ListId = createdList.Id
            };
        }

        public async Task<DriveDto> RenameLibraryAsync(string driveId, string newName)
        {
            var site = await GetSiteAsync();
            if (site?.Id == null)
                throw new InvalidOperationException("Unable to resolve the SharePoint site.");

            var listMetadata = await _graphClient.Drives[driveId].List.Request().GetAsync();
            var updatedList = await _graphClient.Sites[site.Id].Lists[listMetadata.Id].Request().UpdateAsync(new Microsoft.Graph.List
            {
                DisplayName = newName
            });
            var drive = await _graphClient.Sites[site.Id].Lists[updatedList.Id].Drive.Request().GetAsync();
            _cache.Remove(LibrariesCacheKey);

            return new DriveDto
            {
                Id = drive.Id,
                Name = drive.Name,
                DriveType = drive.DriveType?.ToString(),
                ListId = updatedList.Id
            };
        }

        public async Task DeleteLibraryAsync(string driveId)
        {
            var site = await GetSiteAsync();
            if (site?.Id == null)
                throw new InvalidOperationException("Unable to resolve the SharePoint site.");

            var listMetadata = await _graphClient.Drives[driveId].List.Request().GetAsync();
            await _graphClient.Sites[site.Id].Lists[listMetadata.Id].Request().DeleteAsync();
            _cache.Remove(LibrariesCacheKey);
        }

        public async Task<SpItemDto> CreateFolderAsync(string driveId, string? parentFolderId, string folderName)
        {
            var parentReference = string.IsNullOrEmpty(parentFolderId) ? "root" : parentFolderId;
            var folder = new DriveItem
            {
                Name = folderName,
                Folder = new Folder { },
            };

            var createdItem = await _graphClient.Drives[driveId].Items[parentReference].Children.Request().AddAsync(folder);
            InvalidateContentsCache();

            return MapDriveItem(createdItem);
        }

        public async Task<SpItemDto> RenameItemAsync(string driveId, string itemId, string newName)
        {
            var updatedItem = new DriveItem
            {
                Name = newName
            };

            var renamedItem = await _graphClient.Drives[driveId].Items[itemId].Request().UpdateAsync(updatedItem);
            InvalidateContentsCache();
            return MapDriveItem(renamedItem);
        }

        public async Task DeleteItemAsync(string driveId, string itemId)
        {
            await _graphClient.Drives[driveId].Items[itemId].Request().DeleteAsync();
            InvalidateContentsCache();
        }

        public async Task<SpItemDto> UploadFileAsync(string driveId, string? folderId, string fileName, System.IO.Stream fileStream)
        {
            var targetFolderId = string.IsNullOrEmpty(folderId) ? "root" : folderId;
            var uploadedItem = await _graphClient.Drives[driveId].Items[targetFolderId]
                .ItemWithPath(fileName)
                .Content
                .Request()
                .PutAsync<DriveItem>(fileStream);
            InvalidateContentsCache();

            return MapDriveItem(uploadedItem);
        }

        private string BuildContentsCacheKey(string driveId, string? folderId, bool recursive)
        {
            return $"sharepoint:contents:{_contentsCacheVersion}:{driveId}:{folderId ?? "root"}:{recursive}";
        }

        private void InvalidateContentsCache()
        {
            Interlocked.Increment(ref _contentsCacheVersion);
        }

        private static SpItemDto MapDriveItem(DriveItem item)
        {
            return new SpItemDto
            {
                Id = item.Id,
                Name = item.Name,
                WebUrl = item.WebUrl,
                IsFolder = item.Folder != null,
                Size = item.Size,
                CreatedDateTime = item.CreatedDateTime,
                LastModifiedDateTime = item.LastModifiedDateTime,
                ParentReference = item.ParentReference?.Id,
                Extension = item.Folder != null ? "folder" : System.IO.Path.GetExtension(item.Name)?.TrimStart('.')
            };
        }
    }
}
