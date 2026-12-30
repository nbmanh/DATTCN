# Minh chứng chạy ProjectHub · 11/12/2026

Đã chạy các màn hình của bốn vai trò bằng tài khoản demo. Thao tác gồm mở trang, lọc, xem mục và mở biểu mẫu; không lưu, xóa, công bố hoặc gửi dữ liệu thật.

- Ảnh chức năng: 77
- Trang HTTP 200: 76
- `/Student/ReportTemplates` trả HTTP 404 khi tài khoản demo chưa được phân vị trí thực tập.
- Trợ lý AI mở được ở bốn vai trò; câu trả lời sinh viên trả HTTP 503 do chưa cấu hình khóa OpenAI trong User Secrets.
- Lỗi tìm kiếm ở Kho lưu trữ Quản trị đã sửa và retest HTTP 200.

## Video chạy các trang

- [Quản trị và Giáo vụ](./admin-walkthrough-detailed.webm)
- [Giảng viên](./lecturer-walkthrough-detailed.webm)
- [Sinh viên](./student-walkthrough-detailed.webm)
- [Doanh nghiệp](./enterprise-walkthrough-detailed.webm)

## Video trợ lý AI

- [Quản trị và Giáo vụ](./admin-assistant-chat.webm)
- [Giảng viên](./lecturer-assistant-chat.webm)
- [Sinh viên](./student-assistant-chat.webm)
- [Doanh nghiệp](./enterprise-assistant-chat.webm)

## Trang và ảnh minh chứng

### Quản trị và Giáo vụ

- **Tài khoản & phân quyền** (`/Admin/Users`) — HTTP 200; Chọn Đang hoạt động → Bấm Lọc danh sách → Mở màn hình Thêm tài khoản mới → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-users-detail.png)
- **Danh mục dùng chung** (`/Admin/Catalog`) — HTTP 200; Nhập từ khóa CNTT → Chọn Khoa → Chọn Khoa → Bấm Tìm → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-catalog-detail.png)
- **Sao lưu dữ liệu** (`/Admin/DatabaseBackups`) — HTTP 200; Mở mục Phục hồi → Bấm Kiểm tra → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-databasebackups-detail.png)
- **Nhật ký hệ thống** (`/Admin/Audit`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-audit-detail.png)
- **Bảng điều hành** (`/Admin/Home`) — HTTP 200; Mở màn hình Tạo đợt tổ chức mới → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-home-detail.png)
- **Đợt tổ chức** (`/Admin/Semesters`) — HTTP 200; Chọn Đồ án chuyên ngành · Học kỳ 1 (2026–20 → Chọn 2026–2027 → Bấm Lọc danh sách → Mở màn hình Tạo đợt mới → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-semesters-detail.png)
- **Duyệt đề tài** (`/Admin/Topics`) — HTTP 200; Chọn 2026–2027 · Học kỳ 1 · Đồ án chuyên ng → Chọn Chờ duyệt → Bấm Lọc → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-topics-detail.png)
- **Quản lý nhóm** (`/Admin/Teams`) — HTTP 200; Chọn 2026–2027 · Học kỳ 1 · Đồ án chuyên ng → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-teams-detail.png)
- **Phân bổ thực tập** (`/Admin/InternshipMatching`) — HTTP 200; Chọn K62 · Thực tập chuyên ngành · Đợt thực → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-internshipmatching-detail.png)
- **Đơn vị và vị trí thực tập** (`/Admin/Companies`) — HTTP 200; Mở màn hình Thêm đơn vị thực tập → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-companies-detail.png)
- **Hội đồng và lịch bảo vệ** (`/Admin/Defenses`) — HTTP 200; Chọn K62 · Đồ án chuyên ngành · Học kỳ 1 ·  → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-defenses-detail.png)
- **Phân công phản biện** (`/Admin/ReviewerAssignments`) — HTTP 200; Mở mục 📊 Bảng cân bằng tải Phản biện & Hướng dẫn của Giả → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-reviewerassignments-detail.png)
- **Kết quả chấm** (`/Admin/Results`) — HTTP 200; Chọn 2026–2027 · Học kỳ 1 · Đồ án chuyên ng → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-results-detail.png)
- **Phiếu đánh giá** (`/Admin/Rubrics`) — HTTP 200; Mở màn hình Tạo phiếu chấm → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-rubrics-detail.png)
- **Phúc khảo** (`/Admin/GradeAppeals`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-gradeappeals-detail.png)
- **Thông báo chung** (`/Announcements`) — HTTP 200; Chọn 📢 Toàn trường / Toàn khóa (Thông báo  → Cuộn xem phần còn lại của trang. [Ảnh](./admin-announcements-detail.png)
- **Thông báo cá nhân** (`/Notifications`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./admin-notifications-detail.png)
- **Trao đổi** (`/Messages`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./admin-messages-detail.png)
- **Lịch chung** (`/Calendar`) — HTTP 200; Chọn K64 · Đồ án học phần · Học kỳ 1 → Cuộn xem phần còn lại của trang. [Ảnh](./admin-calendar-detail.png)
- **Hồ sơ cá nhân** (`/Profile`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./admin-profile-detail.png)
- **Ghép nhóm đồ án** (`/Admin/Matching`) — HTTP 200; Chọn K62 · Đồ án chuyên ngành · Học kỳ 1 → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-matching-detail.png)
- **Phân công thực tập** (`/Admin/Internships`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-internships-detail.png)
- **Mốc tiến độ** (`/Admin/Milestones`) — HTTP 200; Chọn Đồ án chuyên ngành · Học kỳ 1 (2026–20 → Chọn 2026–2027 → Bấm Lọc danh sách → Mở màn hình Tạo đợt mới → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-milestones-detail.png)
- **Báo cáo thống kê** (`/Admin/Reports`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-reports-detail.png)
- **Kỳ học** (`/Admin/AcademicPeriods`) — HTTP 200; Chọn Học kỳ 1 → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-academicperiods-detail.png)
- **Sinh viên trong đợt** (`/Admin/SemesterStudents`) — HTTP 200; Chọn Nguyễn Hoàng Nam → Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-semesterstudents-detail.png)
- **Yêu cầu ngoại lệ** (`/Admin/ExceptionRequests`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-exceptionrequests-detail.png)
- **Kho lưu trữ** (`/Admin/Archives`) — HTTP 200; Nhập từ khóa CNTT → Bấm Tìm kiếm → Cuộn xem phần còn lại của trang → Xác nhận lỗi tìm kiếm đã sửa; HTTP 200. [Ảnh](./admin-admin-archives-detail.png)
- **Nội dung hướng dẫn** (`/Admin/Content`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./admin-admin-content-detail.png)
- **Trợ lý AI** (`/assistant/chat`) — HTTP 200; Mở khung chat. [Ảnh](./admin-assistant-chat.png) Ghi nhận: Khung chat đã bật và mở được. Kiểm tra câu trả lời AI của sinh viên trả HTTP 503 do chưa có khóa OpenAI trong User Secrets.

### Giảng viên

- **Tổng quan giảng viên** (`/Lecturer/Home`) — HTTP 200; Mở màn hình Xem lớp → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-home-detail.png)
- **Lớp học phần phụ trách** (`/Lecturer/Courses`) — HTTP 200; Chọn Kỹ thuật phần mềm → Bấm Lọc → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-courses-detail.png)
- **Quản lý đề tài** (`/Lecturer/Topics`) — HTTP 200; Mở mục Chi tiết đề tài → Mở mục Chi tiết đề tài → Mở mục Chi tiết đề tài → Chọn Kỹ thuật phần mềm → Bấm Lọc → Mở màn hình Thêm đề tài → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-topics-detail.png)
- **Quản lý nhóm sinh viên** (`/Lecturer/Teams`) — HTTP 200; Chọn Kỹ thuật phần mềm → Bấm Lọc → Mở màn hình Tạo nhóm thủ công → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-teams-detail.png)
- **Tiến độ và bài nộp** (`/Lecturer/Submissions`) — HTTP 200; Mở mục + Tự tạo mốc nộp bài mới cho đợt đang chọn → Chọn Khoa học máy tính → Chọn Khóa K64 → Bấm Lọc → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-submissions-detail.png)
- **Sinh viên hướng dẫn** (`/Lecturer/SupervisedStudents`) — HTTP 200; Chọn Kỹ thuật phần mềm → Chọn Khóa K62 → Bấm Lọc → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-supervisedstudents-detail.png)
- **Lịch hướng dẫn** (`/Lecturer/GuidanceMeetings`) — HTTP 200; Bấm Lọc → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-guidancemeetings-detail.png)
- **Sinh viên thực tập phụ trách** (`/Lecturer/Internships`) — HTTP 200; Bấm Lọc → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-internships-detail.png)
- **Hội đồng và lịch bảo vệ** (`/Lecturer/Defenses`) — HTTP 200; Nhập từ khóa CNTT → Bấm Lọc → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-defenses-detail.png)
- **Chấm điểm** (`/Lecturer/Grades`) — HTTP 200; Nhập từ khóa CNTT → Bấm Lọc → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-grades-detail.png)
- **Thông báo chung** (`/Announcements`) — HTTP 200; Chọn 📚 Lớp học phần / Đợt · Học kỳ 1 (Khóa → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-announcements-detail.png)
- **Thông báo cá nhân** (`/Notifications`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-notifications-detail.png)
- **Trao đổi** (`/Messages`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-messages-detail.png)
- **Lịch chung** (`/Calendar`) — HTTP 200; Chọn K64 · Đồ án học phần · Học kỳ 1 → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-calendar-detail.png)
- **Hồ sơ cá nhân** (`/Profile`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-profile-detail.png)
- **Danh sách sinh viên lớp** (`/Lecturer/Students`) — HTTP 200; Chọn 2026–2027 · Học kỳ 1 · Đồ án chuyên ng → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-students-detail.png)
- **Đề tài hướng dẫn cá nhân** (`/Lecturer/SupervisedStudents/Topics`) — HTTP 200; Chọn Kỹ thuật phần mềm → Chọn Khóa K62 → Bấm Lọc → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-supervisedstudents-topics-detail.png)
- **Nguyện vọng hướng dẫn** (`/Lecturer/AdvisorPreferences`) — HTTP 200; Chọn K62 — Học kỳ 1 — 2026–2027 → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-advisorpreferences-detail.png)
- **Kho đồ án tham khảo** (`/Lecturer/Archives`) — HTTP 200; Nhập từ khóa CNTT → Bấm Tìm kiếm → Cuộn xem phần còn lại của trang. [Ảnh](./lecturer-lecturer-archives-detail.png)
- **Trợ lý AI** (`/assistant/chat`) — HTTP 200; Mở khung chat. [Ảnh](./lecturer-assistant-chat.png) Ghi nhận: Khung chat đã bật và mở được. Kiểm tra câu trả lời AI của sinh viên trả HTTP 503 do chưa có khóa OpenAI trong User Secrets.

### Sinh viên

- **Việc cần làm** (`/Student/Home`) — HTTP 200; Chọn Đăng ký nhóm & Mã mời → Mở màn hình Xem tất cả → Cuộn xem phần còn lại của trang. [Ảnh](./student-student-home-detail.png)
- **Lập nhóm** (`/Student/Teams`) — HTTP 200; Mở màn hình Thành lập nhóm đồ án → Cuộn xem phần còn lại của trang. [Ảnh](./student-student-teams-detail.png)
- **Đề tài theo học phần** (`/Student/Topics`) — HTTP 200; Chọn Học kỳ 1 · 2026–2027 → Bấm Tra cứu → Mở màn hình Đề xuất đề tài → Cuộn xem phần còn lại của trang. [Ảnh](./student-student-topics-detail.png)
- **Mốc nộp và bài nộp** (`/Student/Submissions`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./student-student-submissions-detail.png)
- **Lịch hướng dẫn** (`/Student/GuidanceMeetings`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./student-student-guidancemeetings-detail.png)
- **Lịch bảo vệ** (`/Student/Defenses`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./student-student-defenses-detail.png)
- **Điểm và nhận xét** (`/Student/Grades`) — HTTP 200; Chọn 2026–2027 · Đợt thực tập doanh nghiệp  → Cuộn xem phần còn lại của trang. [Ảnh](./student-student-grades-detail.png)
- **Phúc khảo** (`/Student/GradeAppeals`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./student-student-gradeappeals-detail.png)
- **Thực tập** (`/Student/Internships`) — HTTP 200; Mở mục Lịch sử (1) → Chọn Đợt thực tập doanh nghiệp · Thực tập c → Chọn Công nghệ thông tin → Bấm Tìm kiếm → Mở màn hình Cập nhật hồ sơ → Cuộn xem phần còn lại của trang. [Ảnh](./student-student-internships-detail.png)
- **Thông báo chung** (`/Announcements`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./student-announcements-detail.png)
- **Thông báo cá nhân** (`/Notifications`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./student-notifications-detail.png)
- **Trao đổi** (`/Messages`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./student-messages-detail.png)
- **Lịch chung** (`/Calendar`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./student-calendar-detail.png)
- **Hồ sơ cá nhân** (`/Profile`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./student-profile-detail.png)
- **Đợt tổ chức** (`/Student/Courses`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./student-student-courses-detail.png)
- **Nguyện vọng đề tài** (`/Student/Preferences`) — HTTP 200; Chọn Học kỳ 1 · 2026–2027 → Bấm Tra cứu → Mở màn hình Đề xuất đề tài → Cuộn xem phần còn lại của trang. [Ảnh](./student-student-preferences-detail.png)
- **Kết quả ghép đề tài** (`/Student/MatchingResults`) — HTTP 200; Chọn Học kỳ 1 · 2026–2027 → Chọn 2026–2027 · Học kỳ 1 · Đồ án chuyên ng → Bấm Tra cứu → Mở màn hình Đề xuất đề tài → Cuộn xem phần còn lại của trang. [Ảnh](./student-student-matchingresults-detail.png)
- **Biểu mẫu báo cáo** (`/Student/ReportTemplates`) — HTTP 404; . [Ảnh](./student-student-reporttemplates-detail.png) Ghi nhận: Trang mẫu chỉ mở khi sinh viên có vị trí thực tập; tài khoản sv.minh chưa được phân vị trí.
- **Kho đồ án tham khảo** (`/Student/Archives`) — HTTP 200; Nhập từ khóa CNTT → Bấm Tìm → Cuộn xem phần còn lại của trang. [Ảnh](./student-student-archives-detail.png)
- **Trợ lý AI** (`/assistant/chat`) — HTTP 200; Mở khung chat → Gửi câu hỏi chung về quy trình đăng ký đề tài. [Ảnh](./student-assistant-chat.png) Ghi nhận: Khung chat đã bật và mở được. Kiểm tra câu trả lời AI của sinh viên trả HTTP 503 do chưa có khóa OpenAI trong User Secrets.

### Doanh nghiệp

- **Cơ hội thực tập** (`/Enterprise/Opportunities`) — HTTP 200; Mở mục Đăng vị trí thực tập → Mở mục Hồ sơ ứng tuyển (1) → Mở mục Lịch sử (1) → Mở mục Báo cáo thực tập 0 báo cáo đã nộp → Mở mục Sinh viên được nhận 0 sinh viên thực tập → Chọn K64 — Đợt thực tập thử nghiệm — 2026–2 → Chọn Mời phỏng vấn → Cuộn xem phần còn lại của trang. [Ảnh](./enterprise-enterprise-opportunities-detail.png)
- **Thông báo chung** (`/Announcements`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./enterprise-announcements-detail.png)
- **Thông báo cá nhân** (`/Notifications`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./enterprise-notifications-detail.png)
- **Trao đổi** (`/Messages`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./enterprise-messages-detail.png)
- **Lịch chung** (`/Calendar`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./enterprise-calendar-detail.png)
- **Hồ sơ cá nhân** (`/Profile`) — HTTP 200; Cuộn xem phần còn lại của trang. [Ảnh](./enterprise-profile-detail.png)
- **Trợ lý AI** (`/assistant/chat`) — HTTP 200; Mở khung chat. [Ảnh](./enterprise-assistant-chat.png) Ghi nhận: Khung chat đã bật và mở được. Kiểm tra câu trả lời AI của sinh viên trả HTTP 503 do chưa có khóa OpenAI trong User Secrets.

- [Báo cáo chạy](./run-report.json)
- [Kiểm tra chat](./chat-report.json)
