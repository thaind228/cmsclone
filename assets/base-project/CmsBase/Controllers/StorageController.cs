using CmsBase.Services;
using Microsoft.AspNetCore.Mvc;


namespace CmsBase.Controllers
{
    [Route("[controller]/[action]")]
    public class StorageController : Controller
    {
        private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".gif", ".webp", ".svg", ".avif", ".bmp", ".ico", ".apng", ".jfif"
        };
        private readonly IStorageService _storageService;
        private readonly PortalAccess _portal;
        private readonly ILogger<StorageController> _logger;

        public StorageController(
            IStorageService storageService,
            PortalAccess portal,
            ILogger<StorageController> logger)
        {
            _storageService = storageService;
            _portal = portal;
            _logger = logger;
        }
        [HttpGet]
        public IActionResult Upload()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(524288000)]
        [RequestFormLimits(MultipartBodyLengthLimit = 524288000)]
        public async Task<IActionResult> Upload(
    List<IFormFile> files,
    string? prefix = "")
        {
            if (files == null || files.Count == 0)
            {
                return Json(new
                {
                    success = false,
                    message = "Không có file upload."
                });
            }

            var succeeded = false;
            try
            {
                var result = await _storageService.UploadAsync(files, prefix);
                succeeded = result.Count > 0;

                return Json(new
                {
                    success = true,
                    files = result,
                    count = result.Count
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Upload");

                return Json(new
                {
                    success = false,
                    message = ex.Message
                });
            }
            finally
            {
                await _portal.LogActivityAsync("storage.upload", succeeded);
            }
        }


        [HttpGet]
        public async Task<IActionResult> GetFiles(
            string? prefix = "",
            int page = 1,
            string? keyword = "",
            bool imageOnly = false)
        {
            try
            {
                const int pageSize = 60;

                if (page < 1)
                    page = 1;

                var showFolders = page == 1 && string.IsNullOrWhiteSpace(keyword);
                var (files, folders) = await _storageService.GetDirectoryAsync(
                    prefix, showFolders, HttpContext.RequestAborted);
                if (imageOnly)
                    files = files.Where(file => IsImage(file.Key)).ToList();

                if (!string.IsNullOrWhiteSpace(keyword))
                {
                    files = files
                        .Where(x => x.Key.Contains(
                            keyword.Trim(),
                            StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }

                var total = files.Count;

                var pagedFiles = files
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();

                return Json(new
                {
                    success = true,
                    files = pagedFiles.Select(file => new
                    {
                        file.Key, file.Url, file.Size, file.LastModified, IsImage = IsImage(file.Key)
                    }),
                    folders,
                    count = pagedFiles.Count,
                    hasMore = page * pageSize < total
                });
            }
            catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                return new EmptyResult();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetFiles");

                return Json(new
                {
                    success = false,
                    message = ex.Message
                });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetFolders(string? prefix = "")
        {
            try
            {
                var folders = await _storageService.GetFoldersAsync(prefix);

                return Json(new
                {
                    success = true,
                    folders
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetFolders");

                return Json(new
                {
                    success = false,
                    message = ex.Message
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateFolder(
            string folderName,
            string? prefix = "")
        {
            var succeeded = false;
            try
            {
                succeeded = await _storageService.CreateFolderAsync(folderName, prefix);

                return Json(new
                {
                    success = succeeded,
                    message = succeeded ? "Tạo thư mục thành công." : "Tạo thư mục thất bại."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "CreateFolder");

                return Json(new
                {
                    success = false,
                    message = ex.Message
                });
            }
            finally
            {
                await _portal.LogActivityAsync("storage.create-folder", succeeded);
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string key)
        {
            var succeeded = false;
            try
            {
                succeeded = await _storageService.DeleteAsync(key);

                return Json(new
                {
                    success = succeeded
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Delete");

                return Json(new
                {
                    success = false,
                    message = ex.Message
                });
            }
            finally
            {
                await _portal.LogActivityAsync("storage.delete-file", succeeded);
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteFolder(
            string folderName,
            string? prefix = "")
        {
            var succeeded = false;
            try
            {
                succeeded = await _storageService.DeleteFolderAsync(
                    folderName, prefix);

                return Json(new
                {
                    success = succeeded,
                    message = succeeded
                        ? "Đã xóa thư mục và toàn bộ file bên trong."
                        : "Xóa thư mục thất bại."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DeleteFolder");

                return Json(new
                {
                    success = false,
                    message = ex.Message
                });
            }
            finally
            {
                await _portal.LogActivityAsync("storage.delete-folder", succeeded);
            }
        }

        [HttpGet]
        public IActionResult ImagePicker(bool imageOnly = false, bool dialog = false)
        {
            ViewData["ImageOnly"] = imageOnly;
            ViewData["PickerDialog"] = dialog;
            return View();
        }

        private static bool IsImage(string key) => ImageExtensions.Contains(Path.GetExtension(key));
    }
}
