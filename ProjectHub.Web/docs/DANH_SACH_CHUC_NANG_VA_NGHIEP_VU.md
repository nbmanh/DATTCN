# Danh sách Chi tiết Chức năng, Nghiệp vụ & Thao tác — ProjectHub

Hệ thống chuyên biệt **Quản lý Đồ án & Thực tập (Capstone & Internship Hub)** hoạt động theo mô hình:
**Nhận đầu vào từ Cổng sinh viên (CSV) → Vận hành quy trình Đồ án & Thực tập → Trả bảng điểm tổng kết về CSV**.

---

## 1. Phân hệ Quản trị & Điều hành (`/Admin`)

### A. System Admin (`Admin`) — Quản trị hệ thống toàn trường
| Chức năng | Đường dẫn | Nghiệp vụ & Thao tác chính |
| :--- | :--- | :--- |
| **Tài khoản & Phân quyền** | `/Admin/Users` | Tạo và quản lý tài khoản, cấp/thu hồi quyền (`Admin`, `DepartmentHead`, `Lecturer`, `Student`); chặn tự xóa hoặc tự hạ quyền System Admin duy nhất. |
| **Danh mục nền tảng** | `/Admin/Catalog` | Quản lý danh mục Khoa, Ngành, Khóa, Môn học phần, Học kỳ. |
| **Sao lưu dữ liệu** | `/Admin/DatabaseBackups` | Sao lưu và phục hồi cơ sở dữ liệu hệ thống. |
| **Nhật ký hệ thống** | `/Admin/Audit` | Theo dõi nhật ký thao tác quan trọng (sửa điểm, khóa đợt, duyệt đề tài). |

### B. Trưởng khoa / Giáo vụ (`DepartmentHead`) — Điều hành đợt đồ án & thực tập trong Khoa
| Chức năng | Đường dẫn | Nghiệp vụ & Thao tác chính |
| :--- | :--- | :--- |
| **Việc cần làm & Cảnh báo** | `/Admin/Home` | Theo dõi tổng quan số liệu, đề tài chờ duyệt, đơn phúc khảo và các yêu cầu ngoại lệ cần xử lý. |
| **Thiết lập Đợt & Đồng bộ CSV** | `/Admin/Semesters` | - Tạo/sửa Đợt đồ án hoặc Thực tập (loại hình, quy mô nhóm Min–Max, trọng số điểm).<br>- **Tải mẫu CSV** (`MaLopHP, MaSV, HoTen, MaGV`) và **Đồng bộ CSV** đầu kỳ để tự động sinh Lớp học phần và gán sinh viên/giảng viên vào đợt. |
| **Đề tài & Nhóm / Phân công HD** | `/Admin/Topics`<br>`/Admin/Teams` | - Kiểm duyệt, phê duyệt hoặc từ chối đề tài do giảng viên/sinh viên đề xuất.<br>- Giám sát danh sách nhóm theo lớp học phần, xử lý ngoại lệ sĩ số lẻ hoặc phân công GVHD. |
| **Thực tập doanh nghiệp** | `/Admin/InternshipMatching`<br>`/Admin/Companies` | - Quản lý doanh nghiệp đối tác, duyệt vị trí tuyển dụng thực tập.<br>- Phân bổ sinh viên vào đơn vị thực tập hoặc duyệt hồ sơ sinh viên tự liên hệ. |
| **Phản biện & Hội đồng bảo vệ** | `/Admin/Defenses`<br>`/Admin/ReviewerAssignments` | - Phân công giảng viên phản biện chéo (tự động chặn trùng GVHD).<br>- Lập tiểu ban Hội đồng bảo vệ, xếp phòng, thời gian và gán nhóm đủ điều kiện vào hội đồng. |
| **Phiếu chấm & Kết quả** | `/Admin/Results`<br>`/Admin/Rubrics`<br>`/Admin/GradeAppeals` | - Thiết lập và công bố Phiếu chấm (Rubric).<br>- Nhận bảng điểm từ giảng viên đẩy lên, kiểm tra và **Công bố điểm** lên cổng sinh viên.<br>- Xử lý đơn phúc khảo và **Xuất bảng điểm trả CSV** về Cổng sinh viên. |

> **Chế độ kiêm nhiệm**: Tài khoản có cả quyền `DepartmentHead`/`Admin` và `Lecturer` có nút chuyển nhanh **`Chế độ: Giảng viên ↔ Quản lý Khoa`** trên Sidebar.

---

## 2. Phân hệ Giảng viên (`/Lecturer`)

### A. Đồ án học phần (theo Lớp học phần)
| Chức năng | Đường dẫn | Nghiệp vụ & Thao tác chính |
| :--- | :--- | :--- |
| **Lớp học phần** | `/Lecturer/Courses` | Xem danh sách các lớp học phần được phân công phụ trách theo Ngành, Khóa, Đợt, Môn học phần. |
| **Đề tài** | `/Lecturer/Topics` | Đăng đề tài cho lớp học phần, chỉnh sửa hoặc xem trạng thái duyệt của Admin. |
| **Nhóm** | `/Lecturer/Teams` | Quản lý các nhóm sinh viên trong lớp, tạo nhóm thủ công, nhập nhóm từ Excel, quy định quy mô nhóm. |
| **Bài nộp tiến độ** | `/Lecturer/Submissions` | - Lọc theo Ngành, Khóa, Học kỳ/Đợt, Môn, Lớp, Nhóm, Mốc nộp.<br>- **Tạo mốc nộp** (theo cả đợt hoặc riêng từng lớp học phần).<br>- Xem file/PDF/GitHub/Drive của sinh viên, **chấm điểm tiến độ (0–10)**, nhập nhận xét và duyệt **Đạt** hoặc **Yêu cầu nộp lại**.<br>- Gửi thông báo nhắc nộp bài còn thiếu. |

### B. Đồ án & Thực tập (Hướng dẫn cá nhân)
| Chức năng | Đường dẫn | Nghiệp vụ & Thao tác chính |
| :--- | :--- | :--- |
| **Danh sách sinh viên** | `/Lecturer/SupervisedStudents` | Theo dõi toàn bộ sinh viên được phân công (Đồ án chuyên ngành, Đồ án tốt nghiệp, Thực tập); xem chi tiết hồ sơ, tiến độ và chấm điểm hướng dẫn. |
| **Quản lý đề tài** | `/Lecturer/SupervisedStudents/Topics` | - Xem xét đề tài do sinh viên tự đề xuất (**Chấp nhận & Giao đề tài**, **Yêu cầu sửa**, **Từ chối**).<br>- Giao đề tài có sẵn hoặc tạo đề tài riêng cho từng sinh viên. |
| **Lịch hướng dẫn** | `/Lecturer/GuidanceMeetings` | - Lọc theo Ngành, Khóa, Đợt, Học phần, Trạng thái.<br>- **Tạo lịch hướng dẫn chung** cho nhóm sinh viên trong học phần (có checkbox chọn tất cả hoặc loại bỏ sinh viên không đủ điều kiện).<br>- Xác nhận lịch hẹn và duyệt nhật ký buổi hướng dẫn. |
| **Sinh viên thực tập** | `/Lecturer/Internships` | Theo dõi nơi thực tập, giấy tiếp nhận, báo cáo tiến độ/cuối kỳ và nhập điểm từ phiếu đánh giá có dấu đỏ của doanh nghiệp. |

### C. Hội đồng & Điểm số
| Chức năng | Đường dẫn | Nghiệp vụ & Thao tác chính |
| :--- | :--- | :--- |
| **Hội đồng & Lịch bảo vệ** | `/Lecturer/Defenses` | Xem lịch hội đồng bảo vệ được phân công (vai trò Chủ tịch, Thư ký, Ủy viên), xem danh sách nhóm và nhập biên bản họp hội đồng. |
| **Điểm** | `/Lecturer/Grades` | - Quy tắc: **Quá trình (50%) + Cuối kỳ (50%)**, tổng kết **≥ 4,0 Đạt**.<br>- **Nhập tay**: Nhập điểm Quá trình (tự điền từ điểm tiến độ nếu có) + điểm Cuối kỳ → **Lưu**.<br>- **Nhập file**: Tải mẫu CSV (`TenNhom, MSSV, HoTen, DeTai, DiemQuaTrinh, DiemCuoiKy`), điền điểm và bấm **Gửi** để đẩy lên Admin công bố. |

---

## 3. Phân hệ Sinh viên (`/Student`)

| Chức năng | Đường dẫn | Nghiệp vụ & Thao tác chính |
| :--- | :--- | :--- |
| **Việc cần làm** | `/Student/Home` | Xem thông báo, hạn nộp sắp tới, tin tức/hướng dẫn và gửi câu hỏi cho Giáo vụ. |
| **Nhóm của tôi** | `/Student/Teams` | Tạo nhóm (người tạo mặc định là Nhóm trưởng), mời thành viên cùng lớp học phần, nhường quyền hoặc giải tán nhóm trước khi chốt. |
| **Đăng ký Đề tài** | `/Student/Topics` | Xem danh sách đề tài mở của lớp/đợt, Nhóm trưởng thực hiện đăng ký đề tài hoặc đề xuất đề tài mới. |
| **Nộp bài tiến độ** | `/Student/Submissions` | Xem các mốc nộp bài, tải lên file báo cáo theo phiên bản (v1, v2...), gắn link GitHub/Drive/Demo và xem nhận xét + điểm tiến độ của giảng viên. |
| **Lịch hướng dẫn** | `/Student/GuidanceMeetings` | Xem lịch hướng dẫn của giảng viên, gửi nhật ký buổi hướng dẫn và đề xuất đổi lịch nếu cần. |
| **Lịch bảo vệ & Điểm** | `/Student/Defenses`<br>`/Student/Grades`<br>`/Student/GradeAppeals` | Xem lịch hội đồng bảo vệ, xem điểm chi tiết sau khi Admin công bố và gửi đơn phúc khảo trong thời hạn quy định. |
| **Thực tập** | `/Student/Internships` | Đăng ký nguyện vọng thực tập, nộp giấy tiếp nhận doanh nghiệp và nộp báo cáo thực tập. |

---

## 4. Cơ chế kỹ thuật & Ràng buộc nghiệp vụ

1. **Chống đăng ký trùng đề tài (Concurrency & Transaction)**:
   - Khi Nhóm trưởng đăng ký đề tài, hệ thống sử dụng `SELECT ... WITH (UPDLOCK, ROWLOCK, HOLDLOCK)` trong Transaction để khóa dòng đề tài, kiểm tra chỉ tiêu `CurrentTeams < MaxTeams` trước khi ghi nhận, ngăn chặn 2 nhóm cùng chiếm 1 suất cuối cùng.
2. **Phân quyền Nhóm trưởng (`Team.LeaderId`)**:
   - Chỉ Nhóm trưởng mới có quyền mời/xóa thành viên, đăng ký hoặc đề xuất đề tài và chốt bài nộp chính thức; thành viên khác chỉ có quyền xem.
3. **Nhật ký hệ thống (`AuditLog` tại `/Admin/Audit`)**:
   - Tự động ghi nhận lịch sử các thao tác quan trọng: duyệt/từ chối đề tài, phân công phản biện, sửa điểm, công bố điểm và khóa/khôi phục đợt.
