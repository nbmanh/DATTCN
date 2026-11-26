# Cấu hình tích hợp trường

## Đăng nhập Google

Google OAuth chỉ liên kết email đã xác minh có đuôi `@vinhuni.edu.vn` với tài khoản ProjectHub đã được Phòng đào tạo tạo sẵn. Người dùng không có tài khoản hoặc tài khoản đã khóa sẽ không được tự đăng ký hay tự nhận vai trò.

Trong Google Cloud Console, tạo OAuth Client loại Web application và khai báo:

- Authorized JavaScript origin: URL thực tế của ProjectHub.
- Authorized redirect URI: `https://<ten-mien-projecthub>/signin-google`.

Lưu thông tin bằng User Secrets tại thư mục project:

```powershell
dotnet user-secrets set "Google:ClientId" "<client-id>"
dotnet user-secrets set "Google:ClientSecret" "<client-secret>"
```

Nút Google chỉ xuất hiện khi đã có Client ID và Client Secret. Không lưu secret vào `appsettings.json` hoặc source control. Cổng USMART và E-learning hiện không có API/SSO liên thông; Google OAuth là cổng đăng nhập riêng theo yêu cầu.

## Nghiệp vụ E-learning đã đối chiếu

Đã xem trang học phần Đồ án và Thực tập bằng tài khoản sinh viên được cấp, chỉ đọc. Moodle tổ chức theo từng học phần; trang cá nhân gom tiến độ, hạn bài và lịch. Trang bài nộp thể hiện số lần nộp, trạng thái nộp/chấm, lần sửa cuối, bình luận và thao tác nạp bài. Học phần thực tập có điểm danh, kế hoạch 15 tuần, mẫu đánh giá riêng cho doanh nghiệp và giảng viên hướng dẫn, cùng báo cáo cuối kỳ/bảo vệ. Quy định môn yêu cầu nhật ký hằng tuần được Mentor xác nhận, báo cáo tiến độ cho giảng viên, phê duyệt trước khi đổi đơn vị/Mentor/nội dung công việc và bảo mật dữ liệu doanh nghiệp.

ProjectHub đã có trang lịch, mốc, phiên bản nộp, phản hồi, nhật ký tuần, xác nhận chuyên cần, kế hoạch tuần, báo cáo, quy trình thay đổi và đánh giá riêng của doanh nghiệp/giảng viên. Yêu cầu ngoại lệ có mục riêng để xin đổi Mentor hoặc nội dung thực tập; cán bộ phê duyệt và ghi nhận cập nhật trước khi đóng yêu cầu. Đợt có thể cấu hình thời lượng theo năm học thay vì cố định 15 tuần. Chưa kết nối Moodle vì chưa có API/SSO được trường cấp; tiến độ, bài nộp và điểm cần nhập/đồng bộ qua nguồn dữ liệu được trường cho phép.

## Nhập danh sách sinh viên và GPA

Admin/Phòng đào tạo dùng chức năng nhập Excel hiện có. Tài khoản, lớp, ngành và GPA phải được nạp/cập nhật từ tệp do trường cung cấp. ProjectHub không đọc trực tiếp USMART hoặc E-learning.

## SMTP Gmail hoặc máy chủ của trường

Đặt host, port `587`, TLS, người gửi và URL công khai trong User Secrets hoặc biến môi trường. Với Gmail, dùng mật khẩu ứng dụng thay cho mật khẩu tài khoản:

```powershell
dotnet user-secrets set "Email:SmtpHost" "smtp.gmail.com"
dotnet user-secrets set "Email:Port" "587"
dotnet user-secrets set "Email:EnableSsl" "true"
dotnet user-secrets set "Email:From" "<dia-chi-gui>"
dotnet user-secrets set "Email:UserName" "<dia-chi-gui>"
dotnet user-secrets set "Email:Password" "<mat-khau-ung-dung>"
dotnet user-secrets set "Email:PublicBaseUrl" "https://<ten-mien-projecthub>"
```

## Kiểm tra trùng lặp

Trong Development, nút “Chạy mô phỏng” gọi `IPlagiarismService` và lưu tỷ lệ giả lập để rà giao diện/luồng báo cáo. Đây không phải kết quả kiểm tra đạo văn chính thức. Tích hợp dịch vụ của trường cần triển khai adapter mới cho interface này, không dùng kết quả mô phỏng để xử lý học vụ.

## Rubric

Màn hình tạo rubric bắt đầu với ba tiêu chí 20% / 40% / 40%, thang tối đa 10 điểm. Admin/Phòng đào tạo vẫn có thể đổi tiêu chí và trọng số theo quy định chính thức trước khi công bố.

## Kho lưu trữ

Mỗi đề tài đã lưu trữ được Admin/Phòng đào tạo/trưởng khoa công khai riêng. Sinh viên chỉ thấy tên đề tài, lĩnh vực, đợt và phần tóm tắt đã công khai; không có quyền tải bài nộp hoặc tệp đính kèm đề tài cũ, kể cả khi gọi trực tiếp endpoint. Admin và giảng viên có trang kho riêng để tra cứu báo cáo lưu trữ.

## Sao lưu SQL Server

Ứng dụng có nút sao lưu thủ công ở trang Quản trị > Sao lưu dữ liệu. Script SQL Agent mẫu nằm tại [backup-projecthub.sql](backup-projecthub.sql). Tài khoản SQL Server Agent cần quyền ghi vào thư mục backup trên máy chủ SQL. Đường dẫn, lịch chạy, thời gian lưu và kiểm tra phục hồi phải được chốt với quản trị viên hệ thống của trường.
