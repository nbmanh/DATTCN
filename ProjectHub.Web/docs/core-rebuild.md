# Thiết kế lại phần lõi ProjectHub

## Nguyên tắc

- Giữ nguyên giao diện và nhận diện hiện tại; thay hợp đồng dữ liệu phía sau từng trang.
- Một học phần mở trong kỳ là đơn vị trung tâm của toàn bộ nghiệp vụ.
- Mọi thao tác ghi phải kiểm tra vai trò, quyền trên học phần, trạng thái đợt và thời hạn.
- Không chuyển sinh viên sang khóa/ngành/kỳ/môn khác sau khi học phần đã phát sinh dữ liệu.
- Thử nghiệm trên CSDL mới; CSDL hiện tại chỉ được thay thế sau khi luồng mới chạy ổn.

## Mô hình dữ liệu đích

### Tổ chức và học vụ

- `Users`, `Roles`, `UserRoles`: xác thực và phân quyền.
- `Departments` → `Majors` → `Cohorts` → `AdministrativeClasses`: danh mục có khóa ngoại theo cấp.
- `AcademicPeriods`: kỳ học và năm học.
- `Courses`: danh mục học phần.
- `CourseOfferings`: học phần được mở cho một kỳ, khóa/lớp, giảng viên, thời gian đăng ký và trạng thái.
- `StudentProfiles`: mã sinh viên, lớp hành chính, GPA và tín chỉ.
- `OfferingEnrollments`: danh sách sinh viên được phép tham gia từng học phần; nguồn từ đồng bộ lớp hoặc nhập Excel đã kiểm tra lớp.

### Đồ án

- `Topics`: đề tài của một học phần, giảng viên phụ trách, sức chứa và trạng thái duyệt.
- `TopicPreferences`: nguyện vọng có thứ tự của sinh viên trong học phần.
- `Teams`, `TeamMembers`: nhóm tự chọn hoặc do giảng viên tạo/xếp ngẫu nhiên.
- `MatchingRuns`, `TopicAssignments`: các lần ghép thử, khóa phân công, sửa thủ công và công bố kết quả.
- `Milestones`, `Submissions`, `SubmissionComments`: hạn nộp, phiên bản báo cáo và phản hồi.
- `Rubrics`, `RubricCriteria`, `Evaluations`, `EvaluationScores`: rubric có phiên bản và phiếu chấm theo vai trò.

### Thực tập

- `Enterprises`, `InternshipOpportunities`: doanh nghiệp và vị trí thuộc một học phần thực tập.
- `InternshipApplications`: hồ sơ ứng tuyển, trạng thái và lịch sử xử lý.
- `InternshipPlacements`: nơi thực tập đã được duyệt, người hướng dẫn và kết quả.
- `InternshipLogs`, `InternshipReports`: nhật ký theo tuần và báo cáo cuối kỳ.
- `InternshipEvaluations`: đánh giá theo rubric từ doanh nghiệp và giảng viên.

## Quy tắc nghiệp vụ

1. Admin/giáo vụ tạo kỳ, chọn khoa/ngành/khóa/lớp và học phần từ danh mục, rồi mở `CourseOffering`.
2. Đồng bộ danh sách chỉ lấy sinh viên thuộc lớp con của khóa đã chọn. Nhập Excel phải khớp mã sinh viên và lớp trong danh mục.
3. Sinh viên chỉ đăng ký nhóm, đề tài, nguyện vọng, vị trí thực tập trong học phần mình được ghi danh và đang mở.
4. Ghép tự động tạo bản thử; ghép thủ công sửa bản thử; chỉ công bố sau rà soát, đóng đăng ký và kiểm tra lại sức chứa.
5. Bài nộp gắn với nhóm và mốc của đúng học phần. Chỉ phiên bản mới nhất được chấm.
6. Điểm lưu cả phiên bản rubric và từng tiêu chí; công bố điểm là thao tác riêng.
7. Đợt đã đóng chuyển sang chỉ đọc; dữ liệu nghiệp vụ dùng soft delete khi cần ẩn.
8. Thống kê tính từ học phần, danh sách ghi danh, bài nộp, điểm và hồ sơ thực tập; luôn lọc theo quyền khoa.

## Chuyển đổi

- Giữ bản lưu hiện tại ở `ProjectHub_source_before_rebuild_20261126.zip` và `ProjectHub_before_rebuild_20261126.bak`.
- Triển khai lược đồ mới ở CSDL riêng, kiểm tra các luồng và ánh xạ các view hiện có.
- Chỉ chuyển cấu hình chạy chính sang CSDL mới sau khi hoàn thiện các luồng lõi; không ghi đè bản cũ trong lúc chuyển đổi.
