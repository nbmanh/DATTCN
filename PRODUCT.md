# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

- **Sinh viên:** tạo nhóm, chọn và theo dõi đề tài, nộp báo cáo theo mốc, xem nhận xét/điểm đã công bố; tìm cơ hội thực tập hoặc khai báo nơi tự tìm, cập nhật kế hoạch và nhật ký.
- **Giảng viên:** quản lý đề tài và nhóm, theo dõi tiến độ, nhận xét/chấm đồ án, phản biện và hướng dẫn sinh viên thực tập.
- **Bộ phận quản lý:** quản trị viên, phòng đào tạo và trưởng bộ môn/khoa quản lý các đợt, tài khoản, duyệt hồ sơ, phân công, công bố kết quả và xem báo cáo trong phạm vi được cấp.
- **Doanh nghiệp/người hướng dẫn:** quản lý hồ sơ và vị trí thực tập, xử lý ứng viên, xác nhận nhật ký và đánh giá sinh viên.

Trong trang quản lý tài khoản, các hồ sơ được nhóm riêng thành Admin (gồm vai trò quản trị, phòng đào tạo và trưởng khoa), Giảng viên, Sinh viên và Doanh nghiệp.

## Product Purpose

ProjectHub hỗ trợ nhà trường, sinh viên, giảng viên và doanh nghiệp quản lý các công việc chính của đồ án chuyên ngành và thực tập trên một cổng web. Mục tiêu là để người tham gia biết mình cần xử lý việc gì, hạn nào, hồ sơ đang ở trạng thái nào và kết quả nào đã được công bố.

## Positioning

ProjectHub kết nối quy trình đồ án với quy trình thực tập trong cùng hệ thống, từ tổ chức đợt và phân công đến theo dõi tiến độ, đánh giá và báo cáo. Sinh viên, giảng viên, bộ phận quản lý và doanh nghiệp thao tác theo vai trò và phạm vi dữ liệu của mình.

## Operating Context

- Công việc được tổ chức theo đợt/học kỳ, năm học, khóa, ngành và lớp môn.
- Với đồ án, sinh viên có thể lập nhóm, đăng ký hoặc đề xuất đề tài, xếp nguyện vọng; bộ phận quản lý chạy ghép, điều chỉnh và công bố phân công. Nhóm nộp các phiên bản báo cáo theo mốc; giảng viên hướng dẫn/phản biện đánh giá, sau đó bộ phận quản lý công bố điểm. Sinh viên đặt lịch hướng dẫn, ghi nhật ký buổi gặp và gửi giảng viên xác nhận.
- Với thực tập, sinh viên ứng tuyển vị trí do doanh nghiệp đăng hoặc khai báo nơi tự tìm. Giảng viên và người hướng dẫn doanh nghiệp theo dõi kế hoạch, nhật ký và đánh giá.
- Người dùng cần xem hạn nộp, trạng thái hồ sơ, thông báo, lịch và nhận xét liên quan tới đợt hoặc nhóm của mình. Sinh viên có thể gửi yêu cầu phát sinh cho hồ sơ đồ án/thực tập, bổ sung thông tin khi được yêu cầu và theo dõi lịch sử xử lý.

## Capabilities and Constraints

- Các nhóm chức năng chính gồm: tài khoản và phân quyền; quản lý đợt; hồ sơ và đề tài; nhóm và nguyện vọng; ghép sinh viên với đề tài; bài nộp theo phiên bản và mốc; đánh giá theo tiêu chí; phân công phản biện và lịch bảo vệ; cơ hội và hồ sơ thực tập; nhật ký; trao đổi, thông báo và lịch; yêu cầu phát sinh có trạng thái, hạn phản hồi và lịch sử xử lý; thống kê, xuất báo cáo và nhật ký hệ thống.
- Ghép đề tài có các phương án theo nguyện vọng sinh viên, theo GPA và tối đa hóa nguyện vọng; người quản lý có thể điều chỉnh, khóa phân công và công bố kết quả.
- Giao diện và nội dung sản phẩm bằng tiếng Việt, ưu tiên cách gọi trực tiếp, quen thuộc với sinh viên và giảng viên.
- Ứng dụng hiện có là web ASP.NET Core MVC/Razor trên .NET 9, dùng ASP.NET Identity, Entity Framework Core và SQL Server. Không có ứng dụng di động native.
- Các phần cần tích hợp hoặc hoàn thiện riêng trước khi triển khai chính thức gồm SSO/đồng bộ dữ liệu với hệ thống trường, kiểm tra đạo văn, sao lưu/phục hồi tự động và biểu mẫu giấy tờ chính thức. Email yêu cầu cấu hình SMTP; báo cáo hiện hỗ trợ Excel/CSV và in hoặc lưu PDF từ trình duyệt.
- Tài liệu yêu cầu liệt kê thêm các chức năng theo nhiều giai đoạn; chỉ xem chức năng là hiện có khi đã được triển khai trong mã nguồn.

## Brand Commitments

- Tên sản phẩm hiện dùng: ProjectHub.
- Cách viết trong giao diện cần rõ nghĩa, gần gũi với sinh viên và giảng viên; tránh tiêu đề chung chung hoặc lời quảng bá không mô tả đúng chức năng.

## Evidence on Hand

- `../README.md`: mô tả công nghệ, vai trò, luồng vận hành, hướng dẫn chạy và các phần cần cấu hình khi triển khai.
- `docs/Danh sách chức năng website quản lý thực tập và đồ án sinh viên.docx`: danh mục yêu cầu chức năng, tình huống ngoại lệ và phạm vi ưu tiên.
- `Areas/`, `Controllers/`, `Services/`, `Data/` và `Views/`: mã nguồn các luồng nghiệp vụ hiện có.

## Product Principles

1. Tổ chức công việc theo đợt và mốc thời gian để người dùng theo dõi được bước tiếp theo.
2. Mỗi vai trò chỉ thao tác và xem dữ liệu phù hợp với nhiệm vụ được giao.
3. Giữ lịch sử bài nộp, phân công và xử lý hồ sơ để có thể tra cứu lại.
4. Cho phép người có thẩm quyền rà soát kết quả trước khi công bố cho sinh viên.
5. Ưu tiên hoàn thiện các luồng cốt lõi trong tài liệu yêu cầu; không trình bày chức năng chưa triển khai như thể đã sẵn sàng.
