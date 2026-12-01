# CmsBase

Project nền ASP.NET Core 11 MVC cho CMS con tích hợp CMS Portal, gọi stored procedure SQL Server theo đặc tả nghiệp vụ.

```powershell
dotnet build CmsBase.sln
dotnet run --project CmsBase/CmsBase.csproj --launch-profile https
```

## Cấu hình môi trường

Cấu hình local nằm tại `CmsBase/app/config/appsettings.json`, với `app` cùng cấp `Controllers`. Project nạp tệp từ content root và đưa tệp vào thư mục build/publish.

Trên pod Linux, mount cấu hình triển khai vào đường dẫn tuyệt đối `/config/appsettings.json`. Ứng dụng tự dùng tệp được mount nếu tệp có mặt lúc khởi động, và dùng tệp local khi đường dẫn mount chưa có. Cùng một mã nguồn dùng được ở cả hai môi trường. Biến môi trường và tham số CLI có thể ghi đè giá trị từ JSON.

- `ConnectionStrings__CMS` trỏ đến cơ sở dữ liệu nghiệp vụ ghi trong tài liệu.
- `Portal__BaseUrl` mặc định là `https://localhost:44388/portal`. Khi triển khai, đặt URL gốc của CMS Portal theo môi trường, gồm tiền tố đường dẫn nếu có. CMS con nối `dang-nhap` và `api/access/*` vào URL này. Dùng HTTPS và cùng hostname trên trình duyệt để chia sẻ cookie `cms_vtc_token`. Ở local hai ứng dụng có thể dùng hai cổng khác nhau. Chứng chỉ HTTPS của Portal phải được môi trường chạy CMS con tin cậy.
- `Cms__Code` phải khớp mã CMS con đã đăng ký trên Portal. `cmsbase` là mã mẫu. `Cms__Name` đặt tên hiển thị và `Cms__PathBase` đặt đường dẫn gốc khi triển khai dưới thư mục con.
- Cập nhật `applicationUrl` trong profile chạy chính ở `Properties/launchSettings.json` khi đổi scheme hoặc port của `appSettings:UrlRoot`.
- Giữ các giá trị `Storage` đã cấp khi sao chép cấu hình. Dùng cấu hình riêng của môi trường cho thông tin truy cập thật.

## Nối nghiệp vụ vào project nền

Solution dùng một project web. `DataAccess/DBHelper.cs` hỗ trợ kết nối SQL Server và `Logging/NLogExtensions.cs` nạp cấu hình NLog khi khởi động.

Khi thêm nhóm nghiệp vụ, đặt mã gọi SP và model đầu vào/đầu ra trong `DataAccess`, dùng `CmsDataAccess` dạng `partial` nếu cần nhận cùng `DBHelper`. Thêm controller và Razor view theo từng nhóm chức năng.

View dùng chung sidebar, giao diện sáng/tối và các lớp `cms-list-card`, `cms-list-filters`, `cms-table-region`. Bật plugin qua `ViewData` ở view cần dùng. Ví dụ, `UseSelect2` bật Select2 và `initCmsSelect`.

`CmsBase/DataAccess/spDataAccess.tt` là tùy chọn sinh DAO cho SP nghiệp vụ. Điền danh sách `schema.procedure` và connection string trên bản sao, rồi chạy **Run Custom Tool**. Với CLI .NET Framework, dùng `TextTransform.exe DataAccess/spDataAccess.tt -out DataAccess/spDataAccess.Generated.cs`. Nếu CLI lấy nhầm phiên bản System.Data, truyền `-P` với thư mục chứa `System.Data.dll` đúng kiến trúc của TextTransform. File `spDataAccess.Generated.cs` bổ sung vào lớp DAO dạng partial. T4 chỉ mô tả result set đầu tiên bằng metadata. Với SP dùng nhiều result set hoặc schema động, dùng hợp đồng đã xác minh để viết adapter phù hợp.

## Giữ trạng thái danh sách

Bảng DataTables lưu bộ lọc và số trang theo từng tab bằng `stateSave: true` và `stateDuration: -1`, cho từng bảng nghiệp vụ. Khi dữ liệu thay đổi, khôi phục trang đã lưu hoặc trang hợp lệ gần nhất nếu tổng số trang giảm.

Với danh sách phân trang phía server, giữ bộ lọc và số trang trong query string. Tạo URL quay về từ route danh sách và các tham số lọc đã kiểm tra ngay lúc mở form. Dùng cùng URL sau khi lưu và khi bấm **Quay về** hoặc **Hủy**, kể cả khi form chưa gửi dữ liệu. Sau khi xóa, giữ các bộ lọc và giới hạn số trang theo kết quả mới.

## Chọn ảnh trên form

Bật `ViewData["UseImagePicker"] = true;` trong view chính dùng layout CMS, kể cả khi các trường thêm/sửa nằm trong partial tải qua AJAX. Giữ tên, kiểu input và validation hiện có. Đặt input URL ảnh và nút **Browse** trong cùng `input-group`; mỗi cặp điền vào ô của chính nó.

```cshtml
<label asp-for="ImageUrl" class="form-label">URL ảnh</label>
<div class="input-group">
    <input asp-for="ImageUrl" class="form-control" data-cms-image-url />
    <button type="button" class="btn btn-outline-secondary" data-cms-image-browse>Browse</button>
    <button type="button" class="btn btn-outline-secondary" data-cms-image-preview
            aria-label="Xem trước ảnh" title="Xem trước ảnh">
        <svg xmlns="http://www.w3.org/2000/svg" width="18" height="18" viewBox="0 0 24 24"
             fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"
             stroke-linejoin="round" aria-hidden="true" focusable="false">
            <path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7-10-7-10-7Z" />
            <circle cx="12" cy="12" r="3" />
        </svg>
    </button>
</div>
<span asp-validation-for="ImageUrl" class="text-danger"></span>
```

Popup dùng `StorageController.ImagePicker` và lọc tệp ảnh. Bấm một lần vào ảnh để xem URL ở thanh dưới. Bấm đúp vào ảnh hoặc bấm **Chọn ảnh** để điền URL CDN và phát sự kiện `input` và `change`. Mỗi lượt chỉ chọn một ảnh. Nút xóa trên từng ảnh yêu cầu xác nhận và tự tải lại danh sách sau khi xóa. Tài khoản có JWT hợp lệ và được truy cập CMS này có thể duyệt, chọn, tải ảnh lên, tạo thư mục và xóa trong thư mục Storage đã cấu hình. Các POST dùng mã chống giả mạo.

Kết nối S3 và URL CDN lấy từ mục `Storage` trong tệp JSON cấu hình đang được ứng dụng nạp. Với bản nền, đó là `app/config/appsettings.json` ở local hoặc `/config/appsettings.json` trên pod. Nếu thiếu cấu hình, popup báo tên mục thiếu để kiểm tra. Thử Browse bằng tài khoản CMS thường và mở một ảnh trả về từ đúng bucket và folder đã cấu hình.

## Đăng nhập, menu và phân quyền

- Khi thiếu JWT hoặc Portal trả 401, yêu cầu GET/HEAD đến trang được chuyển đến `https://localhost:44388/portal/dang-nhap` theo cấu hình mặc định. Yêu cầu ghi nhận HTTP 401. Sau đăng nhập, mở CMS con từ trang tổng quan Portal.
- CMS con gửi JWT qua JSON tới `/api/access/user` và `/api/access/menus` để lấy tài khoản và danh sách menu theo mã CMS hiện tại. Người dùng chưa được cấp quyền vào CMS nhận HTTP 403. Khi đăng xuất, CMS con gọi `/api/access/logout` để thu hồi phiên Portal.
- Đăng ký CMS, tạo menu và cấp quyền trên CMS Portal. Dùng đường dẫn công khai tương đối với gốc host, gồm cả tiền tố `Cms:PathBase` nếu có. Ví dụ `/cms-con/san-pham`. Sidebar chỉ hiển thị các mục được cấp quyền từ API menu của CMS hiện tại. Muốn có mục **Tổng quan** trong sidebar, đăng ký mục đó trên Portal.
- Gắn `[PortalMenu("san-pham")]` vào controller hoặc action xem. Gắn thêm `[PortalMenu("san-pham", PortalPermission.Edit)]` cho thêm/sửa hoặc `[PortalMenu("san-pham", PortalPermission.Delete)]` cho xóa. Mã phải khớp mã menu trên Portal. CMS con tìm ID từ danh sách menu của CMS hiện tại rồi gọi `/api/access/check-menu` với `token` và `menuId` để kiểm tra quyền tại thời điểm truy cập. Kiểm tra quyền trên từng action ghi và dùng chống giả mạo cho form POST.

## Ghi nhật ký thao tác

CMS con gửi kết quả thao tác thay đổi dữ liệu qua `POST /api/access/log`. Portal xác thực JWT và ghi vào bảng `portal.CmsActivityLogs`. Mỗi yêu cầu gửi mã CMS, action, kết quả, thời điểm UTC và mã sự kiện. Với màn hình nghiệp vụ, truyền mã menu đã dùng trong `[PortalMenu]` để CMS con lấy đúng ID menu từ danh sách Portal đã cấp.

Gọi `await portal.LogActivityAsync("product.update", succeeded, "san-pham")` một lần khi thao tác kết thúc, kể cả khi nghiệp vụ trả lỗi hoặc ném ngoại lệ. Xác định `succeeded` từ kết quả thao tác hoặc stored procedure. Áp dụng với thêm, sửa, xóa và các thao tác thay đổi trạng thái hoặc dữ liệu như duyệt, bật/tắt và nhập dữ liệu. Các thao tác chỉ đọc, kiểm quyền và đăng xuất dùng luồng hiện có.

CMS Base ghi log ở cấp CMS cho tải tệp, tạo thư mục, xóa tệp và xóa thư mục. Lỗi gửi log được ghi cảnh báo trong ứng dụng và giữ nguyên kết quả nghiệp vụ. Portal cần triển khai endpoint cùng bảng nhật ký trước khi kiểm tra tích hợp.

CMS Base ghi sự kiện `cms.enter` khi người dùng mở thành công trang đầu tiên của CMS con trong một phiên đăng nhập Portal. F5 và mở các trang khác trong cùng CMS dùng chung mã sự kiện. Bộ nhớ đệm của CMS con bỏ qua lượt gửi lặp sau khi Portal xác nhận. Portal dùng `eventId` cố định để chống trùng giữa các instance và sau khi CMS khởi động lại.
