from docx import Document
from docx.shared import Inches, Pt
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_CELL_VERTICAL_ALIGNMENT
from docx.enum.section import WD_SECTION
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from pathlib import Path
from PIL import Image

ROOT=Path(r'D:\đồ án thực tập chuyên ngành')
TMP=ROOT/'tmp'/'cnpm_work'
TEMPLATE=Path(r'C:\Users\NB MANH\Downloads\Word\Mau-do-an-CNPM.docx')
PDF=Path(r'C:\Users\NB MANH\Downloads\PDF\Mau-CNPM.pdf')
IMG=ROOT/'ProjectHub.Web'/'docs'/'anh-chuc-nang'/'images'
OUT=ROOT/'Bao_cao_thuc_tap_chuyen_nganh_ProjectHub.docx'
cover_prefix=TMP/'cover-hires'
import subprocess
subprocess.run([r'C:\Users\NB MANH\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\poppler\Library\bin\pdftoppm.exe','-png','-r','160','-f','1','-l','1',str(PDF),str(cover_prefix)],check=True)
cover=TMP/'cover-hires-01.png'
seal=TMP/'seal.png'
im=Image.open(cover); w,h=im.size
im.crop((int(w*.42),int(h*.16),int(w*.58),int(h*.29))).save(seal)

doc=Document(str(TEMPLATE))
body=doc._element.body
for node in list(body):
    if node.tag != qn('w:sectPr'): body.remove(node)
styles=doc.styles
normal=styles['Normal']; normal.font.name='Times New Roman'; normal.font.size=Pt(14)
normal._element.rPr.rFonts.set(qn('w:eastAsia'),'Times New Roman')
normal.paragraph_format.alignment=WD_ALIGN_PARAGRAPH.JUSTIFY
normal.paragraph_format.first_line_indent=Inches(.39); normal.paragraph_format.line_spacing=1.5; normal.paragraph_format.space_after=Pt(0)
for name in ['Heading 1','Heading 2','Heading 3','Heading 4']:
    s=styles[name]; s.font.name='Times New Roman'; s.font.size=Pt(14); s._element.rPr.rFonts.set(qn('w:eastAsia'),'Times New Roman'); s.paragraph_format.keep_with_next=True
styles['Heading 1'].font.bold=True; styles['Heading 1'].paragraph_format.alignment=WD_ALIGN_PARAGRAPH.CENTER; styles['Heading 1'].paragraph_format.page_break_before=True; styles['Heading 1'].paragraph_format.space_before=Pt(12); styles['Heading 1'].paragraph_format.space_after=Pt(12)
styles['Heading 2'].font.bold=True; styles['Heading 2'].paragraph_format.space_before=Pt(12); styles['Heading 2'].paragraph_format.space_after=Pt(6)
styles['Heading 3'].font.bold=True; styles['Heading 3'].font.italic=True; styles['Heading 3'].paragraph_format.space_before=Pt(8); styles['Heading 3'].paragraph_format.space_after=Pt(4)
styles['Heading 4'].font.italic=True

def margins(s,top=1,bottom=1,left=1,right=1):
    s.page_width=Inches(8.27); s.page_height=Inches(11.69); s.top_margin=Inches(top); s.bottom_margin=Inches(bottom); s.left_margin=Inches(left); s.right_margin=Inches(right); s.header_distance=Inches(.45); s.footer_distance=Inches(.45)
def field(run,instruction,result='1'):
    for tag,attrs,txt in [('fldChar',{'fldCharType':'begin'},None),('instrText',{'{http://www.w3.org/XML/1998/namespace}space':'preserve'},instruction),('fldChar',{'fldCharType':'separate'},None),('t',{},result),('fldChar',{'fldCharType':'end'},None)]:
        e=OxmlElement('w:'+tag)
        for k,v in attrs.items(): e.set(k if k.startswith('{') else qn('w:'+k),v)
        if txt: e.text=txt
        run._r.append(e)
def footer(sec,fmt):
    sec.footer.is_linked_to_previous=False
    f=sec.footer
    for e in list(f._element): f._element.remove(e)
    p=f.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.RIGHT; p.paragraph_format.space_after=Pt(0)
    pp=p._p.get_or_add_pPr(); b=OxmlElement('w:pBdr'); t=OxmlElement('w:top'); t.set(qn('w:val'),'single'); t.set(qn('w:sz'),'4'); t.set(qn('w:space'),'4'); t.set(qn('w:color'),'D9D9D9'); b.append(t); pp.append(b)
    r=p.add_run(); r.font.name='Times New Roman'; r.font.size=Pt(11); field(r,' PAGE \\* roman ' if fmt=='lowerRoman' else ' PAGE ','ii' if fmt=='lowerRoman' else '1')
    pg=sec._sectPr.find(qn('w:pgNumType'))
    if pg is None: pg=OxmlElement('w:pgNumType'); sec._sectPr.append(pg)
    pg.set(qn('w:fmt'),fmt); pg.set(qn('w:start'),'2' if fmt=='lowerRoman' else '1')
def head(text,level): return doc.add_paragraph(text,style=f'Heading {level}')
def para(text,style='Normal'): return doc.add_paragraph(text,style=style)
def center(text,size=14,bold=False):
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.line_spacing=1.15
    r=p.add_run(text); r.bold=bold; r.font.name='Times New Roman'; r.font.size=Pt(size); return p
def shade(c,color):
    sh=OxmlElement('w:shd'); sh.set(qn('w:fill'),color); c._tc.get_or_add_tcPr().append(sh)
def table(headers,rows,widths=None,fs=10):
    t=doc.add_table(rows=1,cols=len(headers)); t.style='Table Grid'; t.alignment=WD_TABLE_ALIGNMENT.CENTER; t.autofit=False
    for j,x in enumerate(headers): t.rows[0].cells[j].text=str(x); shade(t.rows[0].cells[j],'FCE4D6')
    for row in rows:
        cells=t.add_row().cells
        for j,x in enumerate(row): cells[j].text=str(x)
    for ri,row in enumerate(t.rows):
        for j,c in enumerate(row.cells):
            c.vertical_alignment=WD_CELL_VERTICAL_ALIGNMENT.CENTER
            if widths and j<len(widths): c.width=Inches(widths[j])
            for p in c.paragraphs:
                p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.line_spacing=1.0; p.paragraph_format.space_after=Pt(0)
                p.alignment=WD_ALIGN_PARAGRAPH.CENTER if ri==0 else WD_ALIGN_PARAGRAPH.LEFT
                for r in p.runs: r.font.name='Times New Roman'; r.font.size=Pt(fs); r.bold=(ri==0)
    doc.add_paragraph().paragraph_format.space_after=Pt(1)
    return t
def caption(text):
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.line_spacing=1; p.paragraph_format.space_before=Pt(3); p.paragraph_format.space_after=Pt(8)
    r=p.add_run(text); r.font.name='Times New Roman'; r.font.size=Pt(12)
def fig(path,cap,width=6.0):
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.space_after=Pt(0); p.paragraph_format.keep_with_next=True
    p.add_run().add_picture(str(IMG/path),width=Inches(width)); caption(cap)
def pagebreak(): doc.add_page_break()

# Cover mirrors the PDF's blue frame, centered seal and title block, but uses this project's topic.
coversec=doc.sections[0]; margins(coversec,0,0,0,0)
sectPr=coversec._sectPr; borders=OxmlElement('w:pgBorders'); borders.set(qn('w:offsetFrom'),'page')
old=sectPr.find(qn('w:pgBorders'))
if old is not None: sectPr.remove(old)
for edge in ['top','left','bottom','right']:
    e=OxmlElement('w:'+edge); e.set(qn('w:val'),'double'); e.set(qn('w:sz'),'14'); e.set(qn('w:space'),'22'); e.set(qn('w:color'),'000066'); borders.append(e)
sectPr.append(borders)
p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.space_before=Pt(54); p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.line_spacing=1.0
r=p.add_run('TRƯỜNG ĐẠI HỌC VINH\nTRƯỜNG KỸ THUẬT VÀ CÔNG NGHỆ\nKHOA CÔNG NGHỆ THÔNG TIN'); r.bold=True; r.font.name='Times New Roman'; r.font.size=Pt(14)
pic=doc.add_paragraph(); pic.alignment=WD_ALIGN_PARAGRAPH.CENTER; pic.paragraph_format.space_before=Pt(30); pic.paragraph_format.space_after=Pt(20); pic.paragraph_format.first_line_indent=Inches(0); pic.add_run().add_picture(str(seal),width=Inches(1.05))
center('BÁO CÁO HỌC PHẦN',16,True); center('THỰC TẬP CHUYÊN NGÀNH',16,True)
for _ in range(2): doc.add_paragraph()
center('XÂY DỰNG WEBSITE PROJECTHUB',21,True); center('QUẢN LÝ THỰC TẬP VÀ ĐỒ ÁN CHUYÊN NGÀNH',18,True)
for _ in range(1): doc.add_paragraph()
center('SINH VIÊN THỰC HIỆN: [Họ tên - MSSV]',12,True)
center('LỚP: [Mã lớp]',12,True)
center('GIẢNG VIÊN HƯỚNG DẪN: [Họ tên]',13)
for _ in range(4): doc.add_paragraph()
center('Nghệ An, 2026',13,True)

# Front matter.
sec1=doc.add_section(WD_SECTION.NEW_PAGE); margins(sec1); footer(sec1,'lowerRoman')
old=sec1._sectPr.find(qn('w:pgBorders'))
if old is not None: sec1._sectPr.remove(old)
head('MỞ ĐẦU',1)
para('Quá trình tổ chức thực tập và đồ án chuyên ngành liên quan đến nhiều nhóm người dùng và nhiều mốc xử lý: nhà trường mở đợt, sinh viên đăng ký hoặc ứng tuyển, giảng viên hướng dẫn, doanh nghiệp tiếp nhận, các bên theo dõi tiến độ và bộ phận quản lý tổng hợp kết quả. Khi thông tin nằm rải rác trong bảng tính, thư điện tử và các kênh trao đổi riêng, việc kiểm tra trạng thái hồ sơ, hạn nộp và lịch sử xử lý mất nhiều thời gian.')
para('Đề tài xây dựng ProjectHub, một cổng web hỗ trợ quản lý các quy trình thực tập và đồ án chuyên ngành trong cùng hệ thống. Sinh viên, giảng viên, bộ phận quản lý và doanh nghiệp sử dụng các chức năng phù hợp với vai trò của mình để theo dõi đợt, đề tài, hồ sơ, bài nộp, nhận xét, nhật ký và kết quả.')
para('Báo cáo gồm ba chương: Chương 1 xác định bài toán, đối tượng sử dụng và yêu cầu; Chương 2 phân tích quy trình và thiết kế dữ liệu, kiến trúc; Chương 3 mô tả công nghệ, các chức năng đã triển khai và kết quả của ứng dụng.')
pagebreak(); head('LỜI CẢM ƠN',1)
para('Em xin chân thành cảm ơn [Tên giảng viên hướng dẫn] đã hướng dẫn và góp ý trong quá trình thực hiện học phần Thực tập chuyên ngành. Những ý kiến của thầy/cô giúp em xác định phạm vi đề tài, tổ chức các luồng nghiệp vụ và hoàn thiện báo cáo.')
para('Em cũng xin cảm ơn các thầy cô và các cá nhân đã cung cấp yêu cầu, thông tin nghiệp vụ và góp ý cho hệ thống. Em mong nhận được nhận xét để tiếp tục hoàn thiện ProjectHub.')
pagebreak(); head('DANH MỤC CÁC HÌNH',1)
for x in ['Hình 2.1. Màn hình phân công đề tài theo nguyện vọng và tiêu chí','Hình 3.1. Màn hình quản lý đợt đồ án và thực tập','Hình 3.2. Màn hình quản lý đơn vị và vị trí thực tập','Hình 3.3. Khu vực doanh nghiệp quản lý vị trí và ứng viên','Hình 3.4. Màn hình cơ hội thực tập dành cho sinh viên','Hình 3.5. Màn hình bài nộp của sinh viên']:
    p=doc.add_paragraph(x); p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.line_spacing=1.15
pagebreak(); head('DANH MỤC CÁC BẢNG',1)
for x in ['Bảng 1.1. Nhóm người dùng và nhu cầu chính','Bảng 1.2. Yêu cầu chức năng theo phân hệ','Bảng 2.1. Các lớp kiến trúc ProjectHub','Bảng 2.2. Quyền và trách nhiệm theo vai trò','Bảng 2.3. Các thực thể dữ liệu chính','Bảng 3.1. Công nghệ sử dụng','Bảng 3.2. Kịch bản kiểm tra chức năng']:
    p=doc.add_paragraph(x); p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.line_spacing=1.15
pagebreak(); head('MỤC LỤC',1)
p=doc.add_paragraph(); p.paragraph_format.first_line_indent=Inches(0); r=p.add_run()
field(r,' TOC \\o "1-3" \\h \\z \\u ','Mở đầu ........................................ ii')

sec2=doc.add_section(WD_SECTION.NEW_PAGE); margins(sec2); footer(sec2,'decimal')
old=sec2._sectPr.find(qn('w:pgBorders'))
if old is not None: sec2._sectPr.remove(old)

# Chapter 1
head('CHƯƠNG 1. GIỚI THIỆU BÀI TOÁN QUẢN LÝ THỰC TẬP VÀ ĐỒ ÁN',1)
para('Chương này giới thiệu bối cảnh quản lý thực tập và đồ án chuyên ngành, các nhóm người tham gia và những yêu cầu mà ProjectHub giải quyết. Hệ thống ASP.NET Core MVC kết nối các quy trình học vụ, hướng dẫn, doanh nghiệp và sinh viên.')
head('1.1. Bối cảnh và lý do chọn đề tài',2)
para('Một đợt thực tập hoặc đồ án cần phối hợp giữa sinh viên, giảng viên, đơn vị đào tạo và doanh nghiệp. Người quản lý phải mở đợt, thiết lập điều kiện và hạn xử lý; sinh viên cần đăng ký, chọn đề tài hoặc ứng tuyển vị trí; giảng viên theo dõi tiến độ và đánh giá; doanh nghiệp phản hồi hồ sơ, xác nhận nhật ký và nhận xét sinh viên. Mỗi thay đổi có thể ảnh hưởng đến phân công và kết quả cuối kỳ.')
para('Nếu trạng thái và minh chứng được lưu ở nhiều nơi, người dùng khó biết hồ sơ đang chờ ai, hạn nào sắp đến hoặc thay đổi nào đã được duyệt. Việc lưu lịch sử rời rạc cũng làm giảm khả năng tra cứu khi cần rà soát kết quả. Vì vậy đề tài tập trung xây dựng một cổng thống nhất, phân quyền theo vai trò và đợt, đồng thời lưu lại các phiên bản và sự kiện nghiệp vụ quan trọng.')
head('1.2. Mục tiêu và phạm vi',2)
para('Mục tiêu là xây dựng website hỗ trợ quản lý hai nhóm quy trình có liên quan: đồ án chuyên ngành và thực tập doanh nghiệp. Hệ thống hướng tới việc giúp người dùng theo dõi nhiệm vụ, hạn, trạng thái hồ sơ và kết quả đã công bố trong phạm vi quyền của mình.')
para('Phạm vi triển khai gồm quản trị tài khoản và đợt; quản lý đề tài, nhóm và ghép sinh viên; bài nộp theo mốc, lịch hướng dẫn và đánh giá; đơn vị, vị trí và hồ sơ thực tập; kế hoạch tuần, nhật ký, báo cáo và đánh giá; thông báo, trao đổi, báo cáo và nhật ký hệ thống. ProjectHub hiện không kết nối trực tiếp USMART hoặc E-learning; dữ liệu danh sách sinh viên, lớp, ngành và GPA được nhập từ tệp Excel do trường cung cấp.')
head('1.3. Đối tượng sử dụng',2)
table(['Nhóm người dùng','Nhu cầu chính'],[
['Sinh viên','Tạo nhóm, chọn đề tài/nguyện vọng, nộp báo cáo, theo dõi lịch hướng dẫn; tìm vị trí thực tập, cập nhật kế hoạch và nhật ký, xem nhận xét và kết quả đã công bố.'],
['Giảng viên','Đăng ký đề tài, hướng dẫn nhóm, theo dõi bài nộp, xác nhận lịch gặp, đánh giá đồ án và hướng dẫn sinh viên thực tập.'],
['Bộ phận quản lý','Cấu hình đợt, tài khoản và danh mục; duyệt hồ sơ, phân công, tổ chức bảo vệ, công bố kết quả và xem báo cáo theo phạm vi được cấp.'],
['Doanh nghiệp/người hướng dẫn','Quản lý hồ sơ và vị trí thực tập, xử lý ứng viên, xác nhận nhật ký và đánh giá sinh viên.']],[1.5,4.8],10)
caption('Bảng 1.1. Nhóm người dùng và nhu cầu chính')
head('1.4. Yêu cầu chức năng',2)
table(['Phân hệ','Chức năng tiêu biểu'],[
['Quản trị','Tài khoản, vai trò, phân quyền theo khoa/đợt; danh mục; nhập Excel; đợt và mốc; nhật ký hệ thống.'],
['Đồ án','Đề tài, nhóm, nguyện vọng, ghép tự động/thủ công, bài nộp theo phiên bản, lịch hướng dẫn, rubric, phản biện, hội đồng bảo vệ và phúc khảo.'],
['Thực tập','Hồ sơ doanh nghiệp, tin vị trí, ứng tuyển, duyệt nơi tự tìm, phân công, kế hoạch tuần, nhật ký, báo cáo và đánh giá.'],
['Trao đổi','Thông báo, lịch, tin nhắn và góp ý gắn với bài nộp hoặc nhật ký.'],
['Báo cáo','Dashboard, thống kê theo đợt/ngành/giảng viên/doanh nghiệp, xuất Excel/CSV và in/lưu PDF từ trình duyệt.']],[1.35,4.95],10)
caption('Bảng 1.2. Yêu cầu chức năng theo phân hệ')
head('1.5. Yêu cầu phi chức năng và giới hạn tích hợp',2)
para('Hệ thống phân quyền ở máy chủ theo vai trò và phạm vi dữ liệu; dùng ASP.NET Core Identity để xác thực; kiểm tra tệp tải lên; ghi nhật ký cho các thao tác cần truy vết; hỗ trợ bố cục giao diện cho máy tính và thiết bị nhỏ. Các quy trình theo đợt có thể chuyển sang chỉ đọc khi đợt đóng hoặc lưu trữ.')
para('Một số khả năng phụ thuộc cấu hình hoặc dịch vụ bên ngoài. Google OAuth chỉ hoạt động khi được cấu hình Client ID/Secret; email cần SMTP; kiểm tra đạo văn hiện dùng mock service trong môi trường phát triển; việc tích hợp hệ thống trường chưa có API/SSO được cấp. Báo cáo này phân biệt các phần đã có trong ứng dụng với các giới hạn cấu hình khi triển khai.')

# Chapter 2
head('CHƯƠNG 2. PHÂN TÍCH VÀ THIẾT KẾ PROJECTHUB',1)
para('Chương 2 mô tả kiến trúc ứng dụng, vai trò và các quy trình nghiệp vụ chính. Thiết kế đặt hai luồng thực tập và đồ án trên cùng mô hình đợt, nhưng tách dữ liệu và thao tác đặc thù để mỗi quy trình có thể kiểm soát trạng thái riêng.')
head('2.1. Kiến trúc tổng thể',2)
para('ProjectHub được xây dựng bằng ASP.NET Core MVC/Razor trên .NET 9. Lớp giao diện gồm các khu vực Admin, Student, Lecturer và Enterprise; controller tiếp nhận yêu cầu và áp dụng xác thực; service chứa nghiệp vụ dùng chung như ghép đề tài, ghép thực tập, đánh giá, tính điểm, điều kiện tham gia, nhắc hạn và sao lưu. Entity Framework Core ánh xạ mô hình sang SQL Server; ASP.NET Core Identity quản lý người dùng, vai trò và cookie xác thực.')
table(['Lớp','Thành phần','Trách nhiệm'],[
['Giao diện','Areas, Views, ViewModels, wwwroot','Hiển thị màn hình theo vai trò, nhận dữ liệu biểu mẫu và thông báo trạng thái.'],
['Xử lý yêu cầu','Controllers, MVC filters','Kiểm tra quyền, nhận yêu cầu HTTP, điều phối nghiệp vụ và trả kết quả.'],
['Nghiệp vụ','Services, Infrastructure','Điều kiện đợt, ghép, đánh giá, thông báo, audit, lưu tệp và sao lưu.'],
['Dữ liệu','EF Core, AppDbContext, SQL Server','Lưu người dùng, hồ sơ, đợt, đề tài, bài nộp, hồ sơ thực tập và lịch sử.']],[1.0,2.0,3.3],10)
caption('Bảng 2.1. Các lớp kiến trúc ProjectHub')
head('2.2. Phân quyền và trách nhiệm',2)
table(['Vai trò','Trách nhiệm trong hệ thống'],[
['Quản trị/Phòng đào tạo/Trưởng khoa','Quản lý đợt, người dùng và dữ liệu nền; duyệt, phân công, khóa/công bố kết quả và xem báo cáo theo phạm vi.'],
['Giảng viên','Quản lý đề tài, hướng dẫn, phản biện, lịch gặp, bài nộp và đánh giá.'],
['Sinh viên','Tham gia đợt đủ điều kiện; chọn nhóm/nguyện vọng; gửi bài, nhật ký và yêu cầu; xem kết quả trong phạm vi được phép.'],
['Doanh nghiệp','Quản lý vị trí, hồ sơ ứng tuyển, sinh viên được tiếp nhận, nhật ký và đánh giá thực tập.']],[1.9,4.4],10)
caption('Bảng 2.2. Quyền và trách nhiệm theo vai trò')
head('2.3. Quy trình đồ án chuyên ngành',2)
para('Bộ phận quản lý tạo đợt và thiết lập hạn, điều kiện cùng danh sách sinh viên đủ điều kiện. Giảng viên đăng ký đề tài; sinh viên lập nhóm và xếp nguyện vọng; hệ thống có thể chạy phương án ghép để quản lý xem trước và điều chỉnh. Kết quả được khóa hoặc công bố theo quyền. Trong quá trình thực hiện, nhóm nộp phiên bản báo cáo theo mốc, trao đổi với giảng viên, nhận đánh giá theo rubric và tham gia quy trình phản biện/bảo vệ.')
para('Các thuật toán ghép đề tài hiện có gồm Gale–Shapley theo hai hướng đề xuất, Serial Dictatorship theo GPA và Hungarian tối đa hóa tổng mức ưu tiên. Kết quả có thể được xem trước, chỉnh sửa thủ công, khóa cặp và công bố; lịch sử lần chạy cùng tham số được lưu.')
fig(Path('Admin')/'admin-matching.jpg','Hình 2.1. Màn hình phân công đề tài theo nguyện vọng và tiêu chí',6.25)
head('2.4. Quy trình thực tập',2)
para('Doanh nghiệp có hồ sơ trong hệ thống và đăng vị trí gắn với đợt thực tập. Khoa duyệt vị trí; sinh viên tìm kiếm, nộp hồ sơ kèm CV và theo dõi phản hồi như chờ xử lý, phỏng vấn, được nhận hoặc từ chối. Sinh viên cũng có thể khai báo đơn vị tự tìm để khoa xét duyệt và phân công người hướng dẫn của trường cùng người hướng dẫn tại doanh nghiệp.')
para('Sau khi được phân công, sinh viên cập nhật kế hoạch theo tuần, ghi nhật ký công việc, kết quả và khó khăn, nộp báo cáo định kỳ hoặc cuối kỳ. Người hướng dẫn xác nhận chuyên cần, góp ý và đánh giá theo rubric. Các lần chuyển trạng thái quan trọng của hồ sơ ứng tuyển và nơi thực tập được ghi thành sự kiện để tra cứu.')
head('2.5. Thiết kế dữ liệu',2)
para('Mô hình dữ liệu dùng khóa định danh Guid và các quan hệ giữa đợt, người dùng, đề tài, nhóm, bài nộp, doanh nghiệp, vị trí, hồ sơ ứng tuyển, nơi thực tập, nhật ký và phiếu đánh giá. Hồ sơ sinh viên và giảng viên được tách thành StudentProfile và LecturerProfile; vai trò tài khoản được quản lý bằng Identity.')
table(['Nhóm thực thể','Dữ liệu tiêu biểu','Quan hệ nghiệp vụ'],[
['Tài khoản','AppUser, AppRole, StudentProfile, LecturerProfile','Tài khoản có thể mang nhiều vai trò; hồ sơ học vụ tách riêng.'],
['Đợt và đồ án','Semester, Topic, Team, TopicPreference, MatchingRun','Đề tài và nguyện vọng thuộc đợt; kết quả ghép lưu theo từng lần chạy.'],
['Bài nộp và đánh giá','Milestone, Submission, Rubric, Evaluation','Bài nộp có mốc/phiên bản; phiếu đánh giá gắn rubric và người chấm.'],
['Thực tập','Company, InternshipOpportunity, InternshipApplication, InternshipPlacement','Vị trí thuộc doanh nghiệp và đợt; hồ sơ ứng tuyển và nơi thực tập liên kết sinh viên.'],
['Theo dõi thực tập','InternshipWeeklyPlan, InternshipLog, InternshipReport, InternshipEvaluation','Kế hoạch, nhật ký, báo cáo và đánh giá gắn với nơi thực tập.'],
['Lịch sử và trao đổi','Events, comments, notifications, audit log','Lưu trạng thái, người thực hiện, thời điểm và phản hồi.']],[1.35,2.3,3.0],9)
caption('Bảng 2.3. Các thực thể dữ liệu chính')
head('2.6. Kiểm soát trạng thái và bảo mật',2)
para('Các thao tác ghi kiểm tra quyền, trạng thái hoạt động của đợt và quan hệ giữa người dùng với hồ sơ. Đợt đóng hoặc lưu trữ chuyển nhiều màn hình sang chỉ đọc; máy chủ chặn yêu cầu ghi kể cả khi gọi trực tiếp endpoint. Tệp được kiểm tra định dạng và dung lượng; quyền tải hồ sơ cũ phụ thuộc vai trò. Nhật ký hệ thống ghi người thực hiện, thời điểm và loại thao tác, không ghi mật khẩu.')

# Chapter 3
head('CHƯƠNG 3. XÂY DỰNG VÀ KẾT QUẢ HỆ THỐNG',1)
para('Chương 3 nêu công nghệ, tổ chức mã nguồn và các phân hệ đã triển khai. Ảnh giao diện trong chương được lấy từ các màn hình ProjectHub theo từng vai trò; trạng thái dữ liệu trong ảnh là dữ liệu hiện có của môi trường chụp.')
head('3.1. Công nghệ sử dụng',2)
table(['Công nghệ','Vai trò trong hệ thống'],[
['C# / .NET 9 / ASP.NET Core MVC','Xây dựng ứng dụng web, controller, dịch vụ và giao diện Razor.'],
['ASP.NET Core Identity','Đăng nhập, vai trò, cookie, khóa tài khoản và quy tắc mật khẩu.'],
['Entity Framework Core / SQL Server','Mô hình dữ liệu, truy vấn, migration và lưu trữ nghiệp vụ.'],
['HTML, CSS, JavaScript, Bootstrap/Tabler','Xây dựng giao diện responsive và tương tác phía trình duyệt.'],
['Excel / CSV / PDF in từ trình duyệt','Nhập roster và xuất báo cáo trong các luồng được hỗ trợ.']],[2.1,4.2],10)
caption('Bảng 3.1. Công nghệ sử dụng')
head('3.2. Quản lý đợt và phân công',2)
para('Màn hình quản lý đợt cho phép xem các đợt đồ án và thực tập, thời gian đăng ký, trạng thái và các thao tác cấu hình hạn mức, mốc nộp hoặc lưu trữ. Điều kiện tham gia được dùng nhất quán trong các luồng đăng ký, lập nhóm, chọn nguyện vọng và ghép.')
fig(Path('Admin')/'admin-semesters.jpg','Hình 3.1. Màn hình quản lý đợt đồ án và thực tập',6.3)
head('3.3. Quản lý doanh nghiệp và cơ hội thực tập',2)
para('Khu vực doanh nghiệp hiển thị hồ sơ đối tác, vị trí tuyển dụng, ứng viên, sinh viên được nhận và nhật ký cần xử lý. Doanh nghiệp gửi trạng thái hồ sơ và phản hồi; khoa quản lý duyệt đối tác, vị trí và nơi thực tập tự tìm. Lịch sử trạng thái của hồ sơ giúp các bên theo dõi quá trình xử lý.')
fig(Path('Admin')/'admin-companies.jpg','Hình 3.2. Màn hình quản lý đơn vị và vị trí thực tập',6.3)
fig(Path('Enterprise')/'enterprise-opportunities.jpg','Hình 3.3. Khu vực doanh nghiệp quản lý vị trí và ứng viên',6.3)
head('3.4. Màn hình sinh viên',2)
para('Sinh viên tìm kiếm vị trí theo từ khóa, lĩnh vực và địa điểm; theo dõi hồ sơ ứng tuyển; xem tiến độ thực tập; cập nhật kế hoạch, nhật ký và báo cáo. Với đồ án, sinh viên sử dụng các màn hình nhóm, đề tài, nguyện vọng, bài nộp, lịch hướng dẫn và kết quả.')
fig(Path('Student')/'student-internships.jpg','Hình 3.4. Màn hình cơ hội thực tập dành cho sinh viên',6.3)
fig(Path('Student')/'student-submissions.jpg','Hình 3.5. Màn hình bài nộp của sinh viên',6.3)
head('3.5. Kiểm tra các luồng chính',2)
para('Các luồng được rà soát theo vai trò và trạng thái hồ sơ: truy cập trang cần đăng nhập, quyền Admin/giảng viên/sinh viên/doanh nghiệp, xử lý hồ sơ ứng tuyển, xem kết quả ghép, gửi bài nộp, ghi nhật ký, xác nhận của người hướng dẫn và chuyển đợt sang trạng thái chỉ đọc. Các màn hình nghiệp vụ được kiểm tra sau đăng nhập theo vai trò; ứng dụng hiện chưa có dự án kiểm thử tự động trong solution.')
table(['Luồng kiểm tra','Điều kiện/kiểm soát','Kết quả hệ thống'],[
['Đăng nhập và phân quyền','Vai trò và phạm vi dữ liệu được kiểm tra phía máy chủ.','Trang không có quyền bị chuyển hướng/từ chối truy cập.'],
['Đăng ký/ghép đề tài','Đợt hoạt động, roster, nguyện vọng, giới hạn và cặp khóa.','Chỉ xử lý sinh viên đủ điều kiện; có thể xem trước và công bố kết quả.'],
['Ứng tuyển thực tập','Đợt và vị trí còn mở; hồ sơ lưu trạng thái và sự kiện.','Sinh viên theo dõi phản hồi; doanh nghiệp xử lý ứng viên.'],
['Nhật ký và báo cáo','Hồ sơ thực tập, người hướng dẫn và đợt liên quan.','Lưu kế hoạch/nhật ký/báo cáo và phản hồi, xác nhận theo vai trò.'],
['Đợt đóng hoặc lưu trữ','Máy chủ xác minh trạng thái trước thao tác ghi.','Các màn hình chuyển sang chỉ đọc và endpoint chặn cập nhật.']],[1.35,2.55,2.45],9)
caption('Bảng 3.2. Kịch bản kiểm tra chức năng')
head('3.6. Kết quả và giới hạn hiện tại',2)
para('ProjectHub hiện bao quát luồng quản lý đợt, đề tài, ghép, bài nộp, hướng dẫn, doanh nghiệp, vị trí, nhật ký và đánh giá. Báo cáo hỗ trợ xuất Excel/CSV và in hoặc lưu PDF từ trình duyệt. Các giới hạn cần lưu ý khi triển khai gồm việc nhập dữ liệu đào tạo từ Excel thay vì kết nối trực tiếp USMART/E-learning; cấu hình OAuth và SMTP; dịch vụ đạo văn chính thức; chính sách lưu trữ dữ liệu và lịch sao lưu cần thống nhất với nhà trường.')

head('KẾT LUẬN',1)
head('1. Kết quả đạt được',2)
para('Đề tài đã xây dựng cổng ProjectHub quản lý các quy trình thực tập và đồ án chuyên ngành trên một ứng dụng web. Hệ thống có phân quyền theo vai trò, tổ chức theo đợt, hỗ trợ ghép đề tài, theo dõi bài nộp và lịch hướng dẫn, quản lý vị trí thực tập và hồ sơ sinh viên, cùng các luồng nhật ký, đánh giá, thông báo và báo cáo.')
head('2. Hạn chế',2)
para('Một số tích hợp còn phụ thuộc cấu hình hoặc dịch vụ bên ngoài; dữ liệu roster/GPA cần nhập từ tệp; kiểm tra đạo văn hiện là mô phỏng; biểu mẫu hành chính cần được đối chiếu với mẫu chính thức của trường. Ứng dụng chưa có bộ kiểm thử tự động trong solution.')
head('3. Hướng phát triển',2)
para('Có thể tiếp tục kết nối nguồn dữ liệu đào tạo được nhà trường cấp phép, triển khai dịch vụ đạo văn chính thức, hoàn thiện quy trình lưu trữ và phục hồi, bổ sung kiểm thử tự động cho các luồng nhiều vai trò và rà soát biểu mẫu với đơn vị đào tạo.')

head('TÀI LIỆU THAM KHẢO',1)
refs=[
'[1] ProjectHub, README.md, giới thiệu ứng dụng, công nghệ và hướng dẫn cấu hình, 2026.',
'[2] ProjectHub, ProjectHub.Web/PRODUCT.md, mô tả mục đích, người dùng và phạm vi sản phẩm, 2026.',
'[3] ProjectHub, Models/Entities/InternshipEntities.cs và MatchingEntities.cs, mô hình dữ liệu nghiệp vụ.',
'[4] ProjectHub, Danh sách chức năng website quản lý thực tập và đồ án sinh viên, tài liệu yêu cầu.',
'[5] ProjectHub, docs/bao-cao-doi-chieu-chuc-nang.md, tài liệu đối chiếu trạng thái triển khai, 2026.',
'[6] ProjectHub, docs/anh-chuc-nang/README.md, danh mục ảnh các màn hình theo vai trò, 2026.'
]
for x in refs:
    p=doc.add_paragraph(x); p.paragraph_format.first_line_indent=Inches(-.28); p.paragraph_format.left_indent=Inches(.28); p.paragraph_format.line_spacing=1.15; p.alignment=WD_ALIGN_PARAGRAPH.LEFT

upd=OxmlElement('w:updateFields'); upd.set(qn('w:val'),'true'); doc.settings._element.append(upd)
doc.core_properties.title='Báo cáo thực tập chuyên ngành - ProjectHub'
doc.core_properties.subject='Xây dựng website quản lý thực tập và đồ án chuyên ngành'
doc.core_properties.author='[Họ tên sinh viên]'
doc.save(str(OUT))
print(OUT)
