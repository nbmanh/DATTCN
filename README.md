# ProjectHub

ProjectHub là ứng dụng ASP.NET Core MVC quản lý đồ án chuyên ngành và thực tập, dùng ASP.NET Core Identity, Entity Framework Core và SQL Server.

## Chạy ứng dụng

Yêu cầu .NET 9 SDK và SQL Server. Trong thư mục dự án, đặt chuỗi kết nối và mật khẩu qua User Secrets:

```powershell
cd "D:\đồ án thực tập chuyên ngành\ProjectHub.Web"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=<sql-server>;Database=ProjectHub;Trusted_Connection=True;TrustServerCertificate=True"
dotnet user-secrets set "BootstrapAdmin:UserName" "admin"
dotnet user-secrets set "BootstrapAdmin:Password" "<mật-khẩu-mạnh>"
dotnet user-secrets set "BootstrapAdmin:Email" "admin@example.local"
dotnet user-secrets set "DemoAccounts:Password" "<mật-khẩu-demo-riêng>"
dotnet restore
dotnet run
```

Ứng dụng tự áp dụng các migration khi khởi động. Tài khoản quản trị và tài khoản demo chỉ được tạo khi đã cấu hình mật khẩu. Không lưu mật khẩu hoặc thông tin SMTP trong `appsettings*.json`.

Trong môi trường Development, tài khoản doanh nghiệp thử nghiệm là `dn.demo`. Mật khẩu dùng chung được lưu trong User Secrets; trang đăng nhập chỉ điền tên tài khoản, không tự điền mật khẩu.

## Cấu trúc

```text
ProjectHub.sln
├── .editorconfig
├── README.md
└── ProjectHub.Web/
    ├── Areas/             # Trang và xử lý theo vai trò
    ├── Controllers/       # Chức năng dùng chung
    ├── Data/              # DbContext và khởi tạo dữ liệu
    ├── Infrastructure/    # Middleware và tiện ích
    ├── Migrations/        # Lịch sử thay đổi cơ sở dữ liệu
    ├── Models/Entities/   # Thực thể theo nghiệp vụ
    ├── Services/          # Nghiệp vụ dùng chung
    ├── ViewModels/        # Dữ liệu trao đổi với giao diện
    ├── Views/             # Razor views và layout chung
    ├── wwwroot/           # Tabler, CSS, JavaScript và thư viện
    └── docs/              # Tài liệu yêu cầu
```

## Vai trò chính

- **Quản lý:** cấu hình đợt, tài khoản, đề tài, phân công, chấm điểm và báo cáo.
- **Giảng viên:** hướng dẫn nhóm, xác nhận lịch và nhật ký gặp mặt, duyệt đề tài, theo dõi tiến độ và đánh giá đồ án/thực tập.
- **Sinh viên:** chọn đề tài, làm việc theo nhóm, đặt lịch hướng dẫn, nộp bài, theo dõi thực tập và kết quả.
- **Doanh nghiệp:** đăng vị trí thực tập, xử lý hồ sơ và xác nhận nhật ký.

## Tích hợp và cấu hình triển khai

- Google OAuth chỉ liên kết email đã xác minh thuộc `@vinhuni.edu.vn` với tài khoản đã có trong hệ thống. Cấu hình `Google:ClientId` và `Google:ClientSecret` bằng User Secrets; hướng dẫn chi tiết ở [docs/tich-hop-truong.md](ProjectHub.Web/docs/tich-hop-truong.md).
- Danh sách sinh viên, lớp, ngành và GPA được nhập từ Excel do trường cung cấp. ProjectHub không truy cập trực tiếp USMART hoặc E-learning.
- SMTP dùng cổng 587/TLS; để thông tin đăng nhập và URL công khai trong User Secrets hoặc biến môi trường.
- Kiểm tra đạo văn dùng `IPlagiarismService`; môi trường Development có mock để xem luồng. Cần adapter dịch vụ chính thức trước khi dùng kết quả cho học vụ.
- Có sao lưu thủ công từ giao diện Admin và script SQL Server Agent tại `ProjectHub.Web/docs/backup-projecthub.sql`; cần cấu hình thư mục, lịch và retention trên máy SQL.

## Tài liệu yêu cầu

[Danh sách chức năng website quản lý thực tập và đồ án sinh viên](ProjectHub.Web/docs/Danh%20s%C3%A1ch%20ch%E1%BB%A9c%20n%C4%83ng%20website%20qu%E1%BA%A3n%20l%C3%BD%20th%E1%BB%B1c%20t%E1%BA%ADp%20v%C3%A0%20%C4%91%E1%BB%93%20%C3%A1n%20sinh%20vi%C3%AAn.docx)
