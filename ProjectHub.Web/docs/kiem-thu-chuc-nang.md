# Kịch bản kiểm thử chức năng ProjectHub

Mỗi dòng là một kịch bản kiểm thử thủ công cho một chức năng. Đánh dấu `Đạt` hoặc `Lỗi` sau khi chạy trên môi trường Development/Staging.

## Chuẩn bị

- Tài khoản mẫu: `admin`, `gv.nguyen`, `sv.minh`, `sv.linh`, `sv.an`, `dn.demo`. Mật khẩu lấy từ cấu hình môi trường; tài liệu này không lưu mật khẩu.
- Dùng dữ liệu Development hoặc Staging. Không xóa, đóng hay khôi phục dữ liệu trên CSDL đang dùng thật.
- Các bài kiểm thử Google OAuth, email, backup và khôi phục cần cấu hình dịch vụ tương ứng.
- **Chặn kiểm thử hiện tại:** model EF Core có thay đổi chưa được migration phản ánh: `InternshipMatchingRuns`, `InternshipMatchingAssignments` và `InternshipApplications.PreferenceRank`. Đồng bộ migration/CSDL trước khi chạy các ca phụ thuộc CSDL.

## Đăng nhập và tài khoản

| ID | Vai trò | Chức năng / thao tác kiểm thử | Kết quả mong đợi | Kết quả |
|---|---|---|---|---|
| AUTH-01 | Tất cả | Đăng nhập bằng tên tài khoản và mật khẩu hợp lệ | Vào đúng trang theo vai trò | ⬜ |
| AUTH-02 | Tất cả | Đăng nhập với mật khẩu sai | Báo lỗi tiếng Việt, không tiết lộ tài khoản nào tồn tại | ⬜ |
| AUTH-03 | Tất cả | Đăng xuất rồi mở lại URL nội bộ đã lưu | Chuyển về đăng nhập | ⬜ |
| AUTH-04 | Admin | Mở trang phân quyền của vai trò khác | Bị từ chối ở máy chủ | ⬜ |
| AUTH-05 | Sinh viên | Mở trang quản lý Admin bằng URL trực tiếp | Bị từ chối, không lộ dữ liệu | ⬜ |
| AUTH-06 | Sinh viên | Xem và cập nhật hồ sơ của mình | Lưu thông tin hợp lệ; không sửa hồ sơ người khác | ⬜ |
| AUTH-07 | Sinh viên | Đăng nhập Google bằng email trường đã xác minh và tài khoản đã liên kết | Đăng nhập thành công sau khi cấu hình OAuth | ⬜ |
| AUTH-08 | Sinh viên | Đăng nhập Google bằng email ngoài trường/chưa liên kết | Bị từ chối | ⬜ |
| AUTH-09 | Người dùng | Gửi yêu cầu quên mật khẩu với email đã đăng ký | Hiện phản hồi chung; gửi liên kết nếu SMTP hoạt động | ⬜ |

## Quản trị / Phòng đào tạo

| ID | Chức năng / thao tác kiểm thử | Kết quả mong đợi | Kết quả |
|---|---|---|---|
| ADM-01 | Lọc bảng tài khoản lần lượt theo Admin, Giảng viên, Sinh viên, Doanh nghiệp | Mỗi lần chỉ hiện đúng nhóm đã chọn | ⬜ |
| ADM-02 | Tạo, sửa và khóa tài khoản sinh viên | Lưu đúng hồ sơ; tài khoản bị khóa không đăng nhập được | ⬜ |
| ADM-03 | Nhập danh sách tài khoản từ Excel hợp lệ và có một dòng lỗi | Tạo dòng hợp lệ, báo rõ dòng lỗi, không lưu mật khẩu vào nhật ký | ⬜ |
| ADM-04 | Tạo và sửa đợt đồ án/thực tập | Lưu đúng loại, khoa/ngành, thời gian và trạng thái | ⬜ |
| ADM-05 | Đóng rồi mở lại đợt | Khi đóng, nghiệp vụ ghi bị khóa; mở lại theo quyền quản lý | ⬜ |
| ADM-06 | Lưu trữ và khôi phục đợt | Đợt chuyển chỉ đọc rồi được khôi phục; bản ghi liên quan còn nguyên | ⬜ |
| ADM-07 | Đặt hạn mức hướng dẫn cho giảng viên theo đợt | Hạn mức đúng đợt được áp dụng; đợt khác không bị đổi | ⬜ |
| ADM-08 | Nhập roster từ Excel có mã SV, ngành, GPA, tín chỉ | Sinh viên thuộc đúng đợt; dữ liệu học vụ được cập nhật | ⬜ |
| ADM-09 | Nhập roster với GPA sai định dạng hoặc sinh viên không tồn tại | Báo lỗi theo dòng, không tạo hồ sơ sai | ⬜ |
| ADM-10 | Xuất roster ra Excel | Tệp mở được, đúng đợt và chỉ gồm các cột được phép | ⬜ |
| ADM-11 | Tạo/sửa danh mục khoa, ngành, môn học | Danh mục được lưu và xuất hiện trong biểu mẫu tương ứng | ⬜ |
| ADM-12 | Duyệt hoặc từ chối hồ sơ doanh nghiệp | Trạng thái đổi đúng; từ chối/yêu cầu bổ sung phải có lý do | ⬜ |
| ADM-13 | Duyệt đề tài sinh viên đề xuất | Đề tài đổi trạng thái; sinh viên nhận thông báo và ghi nhận lịch sử | ⬜ |
| ADM-14 | Chạy ghép đồ án ở chế độ thử | Có kết quả dự kiến; chưa công khai cho sinh viên | ⬜ |
| ADM-15 | Điều chỉnh, khóa và công bố kết quả ghép đồ án | Cặp đã khóa không bị thuật toán thay; sinh viên thấy kết quả sau công bố | ⬜ |
| ADM-16 | Tạo mốc nộp và đặt hạn | Mốc gắn đúng đợt; sinh viên/giảng viên thấy đúng hạn | ⬜ |
| ADM-17 | Phân công giảng viên hướng dẫn và phản biện | Phân công đúng nhóm; phản biện không trùng người hướng dẫn | ⬜ |
| ADM-18 | Lập lịch bảo vệ và phân công hội đồng | Không trùng lịch; thành viên và nhóm hiển thị đúng | ⬜ |
| ADM-19 | In biên bản bảo vệ và xuất danh sách hội đồng | Bản in đọc được; Excel tải và mở được | ⬜ |
| ADM-20 | Tạo/sửa rubric với trọng số 20/40/40 | Tổng trọng số được kiểm tra; rubric áp dụng đúng đợt/loại đánh giá | ⬜ |
| ADM-21 | Xem kết quả và công bố/ẩn điểm | Sinh viên chỉ xem điểm khi đã công bố | ⬜ |
| ADM-22 | Chạy ghép thực tập cho hồ sơ ứng tuyển | Kết quả dự kiến gắn đúng ứng viên và vị trí; công bố theo bước riêng | ⬜ |
| ADM-23 | Duyệt hồ sơ nơi thực tập hoặc yêu cầu bổ sung | Trạng thái và lý do được lưu; các bên liên quan nhận thông báo | ⬜ |
| ADM-24 | Xử lý yêu cầu ngoại lệ | Người xử lý, hạn, trạng thái và lịch sử được lưu | ⬜ |
| ADM-25 | Xem báo cáo và xuất Excel/CSV | Số liệu theo đúng khoa/đợt; tệp xuất mở được | ⬜ |
| ADM-26 | Tạo bản backup thủ công | Tạo tệp backup; tên và thời gian được ghi nhận | ⬜ |
| ADM-27 | Khôi phục backup trên CSDL thử nghiệm | Dữ liệu trở về thời điểm backup; CSDL chính không bị tác động | ⬜ |
| ADM-28 | Mở nhật ký audit sau một thao tác quản trị | Có người thực hiện, thời gian và đối tượng; không có mật khẩu | ⬜ |

## Giảng viên

| ID | Chức năng / thao tác kiểm thử | Kết quả mong đợi | Kết quả |
|---|---|---|---|
| LEC-01 | Xem các đợt/môn được phân công | Chỉ thấy dữ liệu thuộc phạm vi được giao | ⬜ |
| LEC-02 | Tạo/sửa đề tài khi đợt đang mở | Lưu đúng đề tài; đợt đóng thì không còn thao tác ghi | ⬜ |
| LEC-03 | Xếp ưu tiên hướng dẫn sinh viên | Thứ tự được lưu theo đợt; không sửa được khi đợt khóa | ⬜ |
| LEC-04 | Xem nhóm và sinh viên được hướng dẫn | Không thấy nhóm ngoài phạm vi phụ trách | ⬜ |
| LEC-05 | Nhận xét bài nộp và kiểm tra tỷ lệ trùng mô phỏng | Nhận xét lưu đúng phiên bản; mock service trả kết quả thử nghiệm | ⬜ |
| LEC-06 | Mở quyền nộp bù cho một sinh viên/mốc | Sinh viên được nộp đến hạn đã đặt; bài nộp được đánh dấu trễ nếu phù hợp | ⬜ |
| LEC-07 | Chấm bài theo rubric | Điểm và nhận xét lưu theo đúng nhóm, mốc và phiên bản | ⬜ |
| LEC-08 | Tạo lịch gặp, ghi nhận nội dung hướng dẫn | Sinh viên thấy lịch và nội dung; lịch gắn đúng nhóm | ⬜ |
| LEC-09 | Xem hồ sơ thực tập, báo cáo và nhật ký được phân công | Chỉ thấy sinh viên thuộc nhóm hướng dẫn | ⬜ |
| LEC-10 | Đánh giá tiến độ/thực tập theo rubric | Điểm lưu đúng đợt; sinh viên chỉ thấy sau công bố | ⬜ |
| LEC-11 | Nhận thông báo về nộp bài, nhật ký và yêu cầu ngoại lệ | Thông báo có liên kết đúng hồ sơ | ⬜ |

## Sinh viên

| ID | Chức năng / thao tác kiểm thử | Kết quả mong đợi | Kết quả |
|---|---|---|---|
| STU-01 | Xem tổng quan và các công việc đến hạn | Liên kết mở đúng trang nghiệp vụ; hạn gần được nhận biết | ⬜ |
| STU-02 | Gửi đề xuất đề tài đủ điều kiện và tệp tham khảo | Đề xuất vào trạng thái chờ duyệt | ⬜ |
| STU-03 | Gửi đề xuất khi không đủ GPA/tín chỉ hoặc ngoài roster | Máy chủ từ chối và nêu lý do phù hợp | ⬜ |
| STU-04 | Tạo nhóm hoặc tham gia bằng mã mời | Nhóm được tạo/tham gia đúng đợt; thành viên xác nhận theo quy trình | ⬜ |
| STU-05 | Xếp nguyện vọng đề tài | Thứ tự được lưu; không nhận đề tài ngoài đợt/roster | ⬜ |
| STU-06 | Xem kết quả ghép và xác nhận kết quả | Chưa công bố thì không xem; sau công bố thấy đúng nhóm/đề tài | ⬜ |
| STU-07 | Nộp bài theo mốc và tải phiên bản đã nộp | Tệp hợp lệ được lưu, đánh số phiên bản và thời điểm | ⬜ |
| STU-08 | Nộp tệp sai định dạng hoặc vượt dung lượng | Bị từ chối bằng thông báo tiếng Việt | ⬜ |
| STU-09 | Xem nhận xét và trao đổi về phiên bản bài nộp | Nhận xét gắn đúng phiên bản; nội dung trao đổi đến đúng người | ⬜ |
| STU-10 | Ứng tuyển vị trí thực tập đã duyệt | Hồ sơ vào trạng thái chờ; doanh nghiệp liên quan thấy hồ sơ | ⬜ |
| STU-11 | Rút hồ sơ hoặc gửi lại sau khi được yêu cầu | Trạng thái và lịch sử ứng tuyển ghi đúng bước | ⬜ |
| STU-12 | Khai báo đơn vị thực tập tự tìm | Hồ sơ chờ duyệt; không tự chuyển thành đã duyệt | ⬜ |
| STU-13 | Xem/tải thư giới thiệu hoặc giấy tiếp nhận | Tài liệu có đúng thông tin cá nhân, đơn vị và đợt | ⬜ |
| STU-14 | Ghi kế hoạch tuần, nhật ký và báo cáo | Nội dung lưu đúng tuần/kỳ; có phiên bản và trạng thái nộp | ⬜ |
| STU-15 | In nhật ký tuần hoặc mẫu báo cáo | Bản in không tràn trang; mẫu Word chỉ hiện trong học phần Thực tập chuyên ngành | ⬜ |
| STU-16 | Xem điểm và rubric | Chỉ thấy điểm đã công bố, đúng trọng số và học phần | ⬜ |
| STU-17 | Gửi yêu cầu ngoại lệ/đổi đề tài | Yêu cầu có trạng thái và lịch sử xử lý | ⬜ |
| STU-18 | Xem kho lưu trữ đợt trước | Chỉ thấy tên đề tài/tóm tắt công khai; không tải được tệp nội bộ | ⬜ |
| STU-19 | Xem lịch, thông báo và tin nhắn | Chỉ thấy nội dung thuộc mình/nhóm mình | ⬜ |

## Doanh nghiệp

| ID | Chức năng / thao tác kiểm thử | Kết quả mong đợi | Kết quả |
|---|---|---|---|
| ENT-01 | Đăng ký tài khoản doanh nghiệp | Tài khoản chờ khoa duyệt; không vào được chức năng doanh nghiệp trước duyệt | ⬜ |
| ENT-02 | Cập nhật hồ sơ doanh nghiệp | Thông tin hợp lệ được lưu đúng doanh nghiệp | ⬜ |
| ENT-03 | Đăng vị trí thực tập | Vị trí chờ duyệt và gắn đúng đợt/doanh nghiệp | ⬜ |
| ENT-04 | Phản hồi hồ sơ ứng tuyển: mời, nhận, từ chối | Trạng thái, phản hồi và lịch sử cập nhật đúng | ⬜ |
| ENT-05 | Tải CV của ứng viên vào vị trí doanh nghiệp mình đăng | Tệp tải đúng; doanh nghiệp khác không truy cập được | ⬜ |
| ENT-06 | Xác nhận nhật ký tuần có mặt/vắng | Sinh viên và giảng viên nhận kết quả; xác nhận không bị ghi đè lần hai | ⬜ |
| ENT-07 | Chấm nhận xét thực tập theo rubric | Phiếu chấm lưu đúng sinh viên và đợt | ⬜ |
| ENT-08 | Trao đổi về báo cáo hoặc nhật ký thực tập | Bình luận gắn đúng bản ghi; bên không liên quan bị từ chối | ⬜ |

## Kiểm tra chung

| ID | Chức năng / thao tác kiểm thử | Kết quả mong đợi | Kết quả |
|---|---|---|---|
| SYS-01 | Thử thao tác ghi khi đợt đóng hoặc lưu trữ | Máy chủ từ chối thao tác; giao diện chỉ đọc | ⬜ |
| SYS-02 | Mở các trang chính ở màn hình rộng và điện thoại | Không tràn ngang; biểu mẫu, bảng và nút vẫn thao tác được | ⬜ |
| SYS-03 | Mở trang lỗi/đường dẫn không tồn tại | Hiện thông báo tiếng Việt, không lộ stack trace | ⬜ |
| SYS-04 | Kiểm tra gửi email nhắc hạn sau khi cấu hình SMTP | Email đến đúng người và không gửi trùng | ⬜ |

## Ghi nhận kết quả

Với mỗi ca, ghi ngày chạy, người chạy, tài khoản vai trò, kết quả `Đạt/Lỗi`, ảnh chụp và mã lỗi nếu có. Chạy ca có thay đổi dữ liệu trên môi trường Staging; không dùng chức năng xóa/khôi phục để thử trực tiếp trên CSDL chính.
