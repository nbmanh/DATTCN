from docx import Document
from docx.shared import Inches, Pt, Cm
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_BREAK
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_CELL_VERTICAL_ALIGNMENT
from docx.enum.section import WD_SECTION
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.enum.style import WD_STYLE_TYPE
from pathlib import Path
import shutil, subprocess, hashlib

ROOT = Path(r'D:\đồ án thực tập chuyên ngành')
TMP = ROOT / 'tmp' / 'cnpm_work'
TEMPLATE = Path(r'C:\Users\NB MANH\Downloads\Word\Mau-do-an-CNPM.docx')
PDF = Path(r'C:\Users\NB MANH\Downloads\PDF\Mau-CNPM.pdf')
OUT = ROOT / 'Do_an_Cong_nghe_phan_mem_Thi_trac_nghiem_truc_tuyen.docx'
PY = Path(r'C:\Users\NB MANH\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe')
POPPLER = Path(r'C:\Users\NB MANH\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\poppler\Library\bin\pdftoppm.exe')

TMP.mkdir(parents=True, exist_ok=True)
cover_prefix = TMP / 'cover-hires'
subprocess.run([str(POPPLER), '-png', '-r', '160', '-f', '1', '-l', '1', str(PDF), str(cover_prefix)], check=True)
cover = TMP / 'cover-hires-01.png'

doc = Document(str(TEMPLATE))
body = doc._element.body
for child in list(body):
    if child.tag != qn('w:sectPr'):
        body.remove(child)

# Keep the reference's styles and theme; make the guide's stated body rules explicit.
styles = doc.styles
normal = styles['Normal']
normal.font.name = 'Times New Roman'; normal.font.size = Pt(14)
normal._element.rPr.rFonts.set(qn('w:eastAsia'), 'Times New Roman')
normal.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
normal.paragraph_format.first_line_indent = Inches(0.39)
normal.paragraph_format.line_spacing = 1.5
normal.paragraph_format.space_after = Pt(0)
for name in ['Heading 1','Heading 2','Heading 3','Heading 4']:
    st = styles[name]
    st.font.name = 'Times New Roman'; st.font.size = Pt(14)
    st._element.rPr.rFonts.set(qn('w:eastAsia'), 'Times New Roman')
    st.paragraph_format.keep_with_next = True
styles['Heading 1'].font.bold = True
styles['Heading 1'].paragraph_format.alignment = WD_ALIGN_PARAGRAPH.CENTER
styles['Heading 1'].paragraph_format.page_break_before = True
styles['Heading 1'].paragraph_format.space_before = Pt(12)
styles['Heading 1'].paragraph_format.space_after = Pt(12)
styles['Heading 2'].font.bold = True
styles['Heading 2'].paragraph_format.space_before = Pt(12)
styles['Heading 2'].paragraph_format.space_after = Pt(6)
styles['Heading 3'].font.bold = True; styles['Heading 3'].font.italic = True
styles['Heading 3'].paragraph_format.space_before = Pt(8)
styles['Heading 3'].paragraph_format.space_after = Pt(4)
styles['Heading 4'].font.italic = True
styles['Heading 4'].paragraph_format.space_before = Pt(6)
styles['Heading 4'].paragraph_format.space_after = Pt(3)
if 'Caption' in styles:
    styles['Caption'].font.name = 'Times New Roman'; styles['Caption'].font.size = Pt(12)
    styles['Caption']._element.rPr.rFonts.set(qn('w:eastAsia'), 'Times New Roman')

def set_margins(section, top=1, bottom=1, left=1, right=1):
    section.page_width = Inches(8.27); section.page_height = Inches(11.69)
    section.top_margin = Inches(top); section.bottom_margin = Inches(bottom)
    section.left_margin = Inches(left); section.right_margin = Inches(right)
    section.header_distance = Inches(.45); section.footer_distance = Inches(.45)

def set_cell_shading(cell, fill):
    tcPr = cell._tc.get_or_add_tcPr(); shd = OxmlElement('w:shd'); shd.set(qn('w:fill'), fill); tcPr.append(shd)

def set_cell_margins(cell, top=75, start=80, bottom=75, end=80):
    tc = cell._tc; tcPr = tc.get_or_add_tcPr(); mar = tcPr.first_child_found_in('w:tcMar')
    if mar is None: mar = OxmlElement('w:tcMar'); tcPr.append(mar)
    for tag,val in [('top',top),('start',start),('bottom',bottom),('end',end)]:
        el = mar.find(qn('w:'+tag))
        if el is None: el = OxmlElement('w:'+tag); mar.append(el)
        el.set(qn('w:w'), str(val)); el.set(qn('w:type'),'dxa')

def add_field(run, instruction, result='1'):
    begin = OxmlElement('w:fldChar'); begin.set(qn('w:fldCharType'),'begin')
    instr = OxmlElement('w:instrText'); instr.set(qn('xml:space'),'preserve'); instr.text = instruction
    separate = OxmlElement('w:fldChar'); separate.set(qn('w:fldCharType'),'separate')
    text = OxmlElement('w:t'); text.text = result
    end = OxmlElement('w:fldChar'); end.set(qn('w:fldCharType'),'end')
    run._r.extend([begin,instr,separate,text,end])

def set_page_num(section, fmt='decimal', start=1):
    sectPr = section._sectPr
    pg = sectPr.find(qn('w:pgNumType'))
    if pg is None: pg = OxmlElement('w:pgNumType'); sectPr.append(pg)
    pg.set(qn('w:fmt'), fmt); pg.set(qn('w:start'), str(start))

def setup_footer(section, fmt='decimal'):
    section.footer.is_linked_to_previous = False
    f = section.footer
    for child in list(f._element):
        if child.tag != qn('w:tblPr'): f._element.remove(child)
    p = f.paragraphs[0] if f.paragraphs else f.add_paragraph()
    p.paragraph_format.space_before = Pt(0); p.paragraph_format.space_after = Pt(0)
    p.alignment = WD_ALIGN_PARAGRAPH.RIGHT
    # Top rule and right-aligned gray page box mirror the guide.
    pPr = p._p.get_or_add_pPr(); borders = OxmlElement('w:pBdr'); top = OxmlElement('w:top')
    top.set(qn('w:val'),'single'); top.set(qn('w:sz'),'4'); top.set(qn('w:space'),'4'); top.set(qn('w:color'),'D9D9D9'); borders.append(top); pPr.append(borders)
    run = p.add_run(); run.font.name='Times New Roman'; run.font.size=Pt(11)
    add_field(run, ' PAGE \\* roman ' if fmt=='lowerRoman' else ' PAGE ', 'ii' if fmt=='lowerRoman' else '1')

def add_body(text, style='Normal'):
    p = doc.add_paragraph(style=style); p.add_run(text); return p

def add_head(text, level=2):
    return doc.add_paragraph(text, style=f'Heading {level}')

def add_caption(text):
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.line_spacing=1.0
    p.paragraph_format.space_before=Pt(4); p.paragraph_format.space_after=Pt(8)
    r=p.add_run(text); r.bold=False; r.font.name='Times New Roman'; r.font.size=Pt(12)
    return p

def add_figure(filename, caption, width=6.0):
    path=TMP/filename
    if not path.exists(): return
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.space_before=Pt(4); p.paragraph_format.space_after=Pt(0)
    p.add_run().add_picture(str(path), width=Inches(width))
    add_caption(caption)

def add_table(headers, rows, widths=None, font_size=11):
    t=doc.add_table(rows=1, cols=len(headers)); t.style='Table Grid'; t.alignment=WD_TABLE_ALIGNMENT.CENTER
    t.autofit=False
    for j,h in enumerate(headers):
        c=t.rows[0].cells[j]; c.text=str(h); set_cell_shading(c,'FCE4D6'); c.vertical_alignment=WD_CELL_VERTICAL_ALIGNMENT.CENTER
    for row in rows:
        cells=t.add_row().cells
        for j,val in enumerate(row): cells[j].text=str(val); cells[j].vertical_alignment=WD_CELL_VERTICAL_ALIGNMENT.CENTER
    for row in t.rows:
        for j,c in enumerate(row.cells):
            set_cell_margins(c)
            if widths and j<len(widths): c.width=Inches(widths[j])
            for p in c.paragraphs:
                p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.line_spacing=1.0; p.paragraph_format.space_after=Pt(0)
                p.alignment=WD_ALIGN_PARAGRAPH.CENTER if row is t.rows[0] else WD_ALIGN_PARAGRAPH.LEFT
                for r in p.runs: r.font.name='Times New Roman'; r.font.size=Pt(font_size)
    for c in t.rows[0].cells:
        for p in c.paragraphs:
            for r in p.runs: r.bold=True
    doc.add_paragraph().paragraph_format.space_after=Pt(1)
    return t

def pagebreak():
    doc.add_page_break()

# Cover: image of the supplied cover, rendered at print resolution.
sec0=doc.sections[0]; set_margins(sec0,0,0,0,0)
p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER
p.paragraph_format.space_after=Pt(0); p.paragraph_format.line_spacing=1.0
p.add_run().add_picture(str(cover), width=Inches(8.27), height=Inches(11.69))

# Preliminary matter uses Roman numerals.
sec1=doc.add_section(WD_SECTION.NEW_PAGE); set_margins(sec1); set_page_num(sec1,'lowerRoman',1); setup_footer(sec1,'lowerRoman')
add_head('MỞ ĐẦU',1)
add_body('Cùng với sự phát triển của công nghệ thông tin và truyền thông, hoạt động kiểm tra, đánh giá trong giáo dục ngày càng có điều kiện chuyển sang môi trường số. Thi trắc nghiệm trực tuyến giúp tổ chức bài thi linh hoạt, rút ngắn thời gian chấm điểm và hỗ trợ lưu trữ kết quả tập trung. Hình thức này cũng đặt ra yêu cầu rõ ràng về bảo mật, tính ổn định và khả năng sử dụng thuận tiện cho sinh viên, giảng viên và người quản trị.')
add_body('Đồ án “Xây dựng hệ thống thi trắc nghiệm trực tuyến” tập trung phân tích quy trình thi, xác định yêu cầu và xây dựng các chức năng quản lý học phần, lớp học phần, bộ đề, bài thi và kết quả. Nhóm lựa chọn PHP và MySQL làm nền tảng phát triển, đồng thời áp dụng cách tổ chức công việc theo các sprint để triển khai từng phần của hệ thống.')
add_body('Nội dung báo cáo gồm ba chương: Chương 1 mô tả bài toán và yêu cầu; Chương 2 phân tích, thiết kế hệ thống và các sprint; Chương 3 trình bày môi trường phát triển, giao diện, xây dựng chức năng và kiểm thử.')

pagebreak(); add_head('LỜI CẢM ƠN',1)
add_body('Nhóm chúng em xin chân thành cảm ơn thầy TS. Cao Thanh Sơn đã hướng dẫn và hỗ trợ trong học phần Công nghệ phần mềm. Những góp ý của thầy giúp nhóm định hình đề tài, phân tích yêu cầu và hoàn thiện các nội dung chính của đồ án “Xây dựng hệ thống thi trắc nghiệm trực tuyến”.')
add_body('Trong quá trình thực hiện, nhóm có cơ hội vận dụng kiến thức về phân tích, thiết kế và phát triển phần mềm, đồng thời rèn luyện cách phối hợp công việc theo sprint. Nhóm xin tiếp thu các ý kiến đóng góp để tiếp tục hoàn thiện sản phẩm.')

pagebreak(); add_head('DANH MỤC CÁC HÌNH',1)
figs=[('Hình 1.1','Giao diện hệ thống tham khảo'),('Hình 2.1','Biểu đồ ca sử dụng quản lý học phần'),('Hình 2.2','Biểu đồ tuần tự quản lý học phần'),('Hình 2.3','Giao diện mẫu danh sách học phần'),('Hình 3.1','Giao diện mẫu dành cho quản trị viên'),('Hình 3.2','Giao diện mẫu dành cho giảng viên và sinh viên'),('Hình 3.3','Công cụ quản lý công việc Trello'),('Hình 3.4','Đoạn mã thêm học phần'),('Hình 3.5','Giao diện quản lý danh sách học phần')]
for a,b in figs:
    p=doc.add_paragraph(); p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.line_spacing=1.15
    p.add_run(f'{a}. {b}')

pagebreak(); add_head('DANH MỤC CÁC BẢNG',1)
for item in ['Bảng 1.1. Ví dụ thông tin học phần lưu trữ thủ công','Bảng 1.2. Phạm vi yêu cầu chức năng theo vai trò','Bảng 2.1. Bảng lưu trữ thông tin học phần','Bảng 3.1. Kiểm thử chức năng quản lý thông tin học phần']:
    p=doc.add_paragraph(item); p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.line_spacing=1.15

pagebreak(); add_head('MỤC LỤC',1)
p=doc.add_paragraph(); p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.line_spacing=1.15
r=p.add_run(); add_field(r, ' TOC \\o "1-3" \\h \\z \\u ', 'Mở đầu ........................................ i')

# Main matter starts a new Arabic-numbered section.
sec2=doc.add_section(WD_SECTION.NEW_PAGE); set_margins(sec2); set_page_num(sec2,'decimal',1); setup_footer(sec2,'decimal')

add_head('CHƯƠNG 1. MÔ TẢ BÀI TOÁN THI TRẮC NGHIỆM',1)
add_body('Thi trắc nghiệm là phương pháp kiểm tra phổ biến nhờ khả năng tổ chức cho nhiều người học và đánh giá kết quả theo tiêu chí thống nhất. Khi quy trình còn thực hiện thủ công, việc chuẩn bị đề, tổ chức thi, chấm điểm và tổng hợp kết quả cần nhiều nhân lực, đồng thời có thể phát sinh sai sót trong lưu trữ hoặc đối chiếu dữ liệu. Chương này mô tả quy trình hiện tại trước khi có phần mềm, khảo sát một số hệ thống liên quan và xác định yêu cầu cho giải pháp mới.')
add_head('1.1. Mô tả tổng quan bài toán',2)
add_body('Tổ chức thi cho số lượng lớn sinh viên đòi hỏi chuẩn bị phòng thi, giám thị, đề thi và thời gian chấm bài. Với cách làm truyền thống, giảng viên phải tổng hợp danh sách dự thi, phân phối đề, thu bài và chấm điểm. Kết quả sau đó được nhập lại để lưu trữ và thông báo. Mỗi bước đều cần phối hợp giữa các bộ phận, nên việc cập nhật chậm hoặc nhầm thông tin có thể ảnh hưởng đến tính chính xác và minh bạch của đánh giá.')
add_body('Việc quản lý đề và kết quả rời rạc cũng gây khó khăn khi cần tra cứu lịch sử, thống kê điểm hoặc so sánh kết quả giữa các lớp. Các kỳ thi đông người còn đòi hỏi nhiều cơ sở vật chất và nhân lực. Những hạn chế đó tạo cơ sở cho việc khảo sát một phương thức quản lý tập trung, tự động hóa các thao tác lặp lại và hỗ trợ theo dõi kết quả.')
add_head('1.2. Quy trình quản lý trước khi có phần mềm',2)
add_head('1.2.1. Quản lý thông tin học phần',3)
add_body('Khi chưa có phần mềm chuyên dụng, thông tin học phần thường được tiếp nhận từ bộ phận đào tạo qua email, văn bản hoặc các buổi họp. Nhân viên giáo vụ ghi nhận dữ liệu vào bảng tính và đối chiếu định kỳ với giảng viên hoặc bộ phận đào tạo. Khi có thay đổi, dữ liệu phải được sửa trong bảng lưu trữ và thông báo lại cho các bên liên quan.')
add_body('Các thông tin thường dùng gồm tên và mã học phần, số tín chỉ, loại học phần, số tiết lý thuyết, thực hành, bài tập và đồ án. Bảng 1.1 minh họa một số trường thông tin học phần.')
add_table(['STT','Tên học phần','Mã học phần','Số TC','Loại HP','LT/TH/BT/ĐA'],[['1','Khai phá dữ liệu','INF30045','3','Tự chọn','30/15/0/0'],['2','Lập trình Web','INF30051','4','Bắt buộc','30/15/0/15']],[.45,1.55,1.1,.55,.85,1.3],10)
add_caption('Bảng 1.1. Ví dụ thông tin học phần lưu trữ thủ công')
add_head('1.2.2. Quản lý thông tin lớp học phần',3)
add_body('Thông tin lớp học phần được tập hợp theo học kỳ và năm học. Quy trình cần liên kết mã lớp với học phần, giảng viên phụ trách và danh sách sinh viên; các thông tin này được cập nhật khi có thay đổi về đăng ký hoặc phân công. Khi dữ liệu lưu ở nhiều tệp, việc kiểm tra sĩ số, tra cứu lớp và đối chiếu danh sách cần thực hiện thủ công.')
add_head('1.2.3. Tổ chức và tổng hợp kết quả thi',3)
add_body('Đề thi và đáp án được chuẩn bị, phân phối theo từng đợt thi. Sau khi thu bài, kết quả được chấm và tổng hợp, rồi lưu để phục vụ tra cứu và báo cáo. Việc tổng hợp bằng tay làm tăng khối lượng công việc, đặc biệt khi cần thống kê số lượng dự thi, điểm trung bình, tỷ lệ hoàn thành hoặc phân loại kết quả.')
add_head('1.3. Một số hệ thống liên quan',2)
add_body('Nền tảng Elearning của Trường Đại học Vinh tại địa chỉ Elearning.vinhuni.edu.vn hỗ trợ tổ chức lớp học trực tuyến, giao bài tập, kiểm tra và quản lý học phần. Đây là hệ thống tham khảo cho nhu cầu tích hợp các hoạt động học tập và đánh giá trên môi trường số.')
add_figure('source_p9_0_Image118.png','Hình 1.1. Giao diện hệ thống tham khảo',5.4)
add_head('1.4. Yêu cầu của hệ thống mới',2)
add_body('Hệ thống cần hỗ trợ ba nhóm người dùng: quản trị viên, giảng viên và sinh viên. Chức năng được phân quyền theo vai trò. Quản trị viên quản lý dữ liệu nền và tài khoản; giảng viên quản lý bài thi, bộ đề và theo dõi kết quả; sinh viên xem bài thi được giao, làm bài trong thời gian quy định và tra cứu kết quả của mình.')
add_head('1.4.1. Yêu cầu chức năng',3)
add_table(['Vai trò','Nhóm chức năng','Mô tả'],[
['Quản trị viên','Tài khoản và phân quyền','Quản lý người dùng, tài khoản và quyền truy cập theo vai trò.'],
['Quản trị viên','Dữ liệu đào tạo','Quản lý học phần, lớp học phần, giảng viên và sinh viên.'],
['Quản trị viên','Đề thi và kết quả','Quản lý bộ đề, bài thi, kết quả và thống kê, báo cáo.'],
['Giảng viên','Tổ chức thi','Tạo bài thi, quản lý danh sách, đặt thời gian và yêu cầu thi.'],
['Giảng viên','Theo dõi và đánh giá','Xem kết quả, đánh giá bộ đề và điều chỉnh câu hỏi.'],
['Sinh viên','Tham gia thi','Đăng nhập, xem danh sách bài thi và làm bài theo thời gian quy định.'],
['Sinh viên','Tra cứu kết quả','Theo dõi kết quả thi cá nhân.']],[1.1,1.65,3.65],10)
add_caption('Bảng 1.2. Phạm vi yêu cầu chức năng theo vai trò')
add_head('1.4.2. Yêu cầu phi chức năng',3)
add_body('Hệ thống cần bảo vệ quyền truy cập và thông tin bài thi, vận hành ổn định trong thời gian tổ chức thi và có giao diện dễ sử dụng. Dữ liệu học phần, lớp, bài thi và kết quả cần được lưu trữ nhất quán để hỗ trợ tra cứu và thống kê. Đây là các yêu cầu chất lượng được nêu trong định hướng của đề tài.')

add_head('CHƯƠNG 2. PHÂN TÍCH VÀ THIẾT KẾ HỆ THỐNG THI TRẮC NGHIỆM TRỰC TUYẾN',1)
add_body('Chương 2 phân tích các nhóm yêu cầu, tác nhân và thiết kế các chức năng theo sprint. Nhóm chia công việc thành những phần nhỏ để triển khai lần lượt từ dữ liệu đào tạo đến hoạt động tổ chức thi. Nội dung dưới đây tập trung vào Sprint 1 về học phần và phạm vi quản lý lớp học phần ở Sprint 2.')
add_head('2.1. Phân tích yêu cầu và xác định tác nhân',2)
add_head('2.1.1. Phân chia chức năng theo sprint',3)
add_body('Kế hoạch trong tài liệu nguồn xác định Sprint 1 cho quản lý học phần và Sprint 2 cho quản lý lớp học phần. Các chức năng quản lý dữ liệu cơ bản tạo nền tảng cho việc liên kết học phần với giảng viên, lớp học, bài thi và kết quả.')
add_table(['Sprint','Nội dung','Phạm vi'],[
['1','Quản lý học phần','Hiển thị danh sách; thêm mới, chỉnh sửa và xóa học phần; quản lý giảng viên phụ trách.'],
['2','Quản lý lớp học phần','Quản lý mã và tên lớp, học phần, giảng viên, năm học, học kỳ và số lượng sinh viên.']],[.65,1.65,4.1],10)
add_head('2.1.2. Các tác nhân',3)
add_body('Sinh viên đăng nhập bằng tài khoản được cấp, xem các bài thi, thực hiện bài thi trong thời gian quy định và theo dõi kết quả cá nhân. Giảng viên tạo bài thi, quản lý danh sách bài thi, đặt thời gian và xem báo cáo kết quả. Quản trị viên quản lý tài khoản, phân quyền, học phần, lớp học phần, bộ đề, bài thi, kết quả và các báo cáo tổng hợp.')
add_head('2.2. Sprint 1: Quản lý thông tin học phần',2)
add_head('2.2.1. Mục tiêu và phạm vi',3)
add_body('Sprint 1 diễn ra từ ngày 10/10/2024 đến ngày 17/10/2024. Mục tiêu là hiển thị danh sách học phần, thêm mới, chỉnh sửa và xóa thông tin, đồng thời quản lý giảng viên phụ trách. Các việc được nêu gồm phân tích dữ liệu, tạo bảng cơ sở dữ liệu, nhập dữ liệu, xây dựng giao diện danh sách và kiểm tra chức năng.')
add_figure('source_p13_0_Image123.jpg','Hình 2.1. Biểu đồ ca sử dụng quản lý học phần',5.6)
add_head('2.2.2. Thiết kế dữ liệu học phần',3)
add_body('Bảng dữ liệu học phần lưu mã, tên, số tín chỉ, loại học phần, số tiết theo hình thức giảng dạy và mô tả. Trường HP_ID là khóa định danh tự tăng. Cấu trúc được mô tả trong Bảng 2.1.')
add_table(['STT','Diễn giải','Tên trường','Kiểu','Mặc định','Ràng buộc','Ghi chú'],[
['1','ID tự động tăng','HP_ID','int (auto)','','PK',''],['2','Mã học phần','HP_MaHP','nvarchar(10)','','',''],['3','Tên học phần','HP_TenHP','nvarchar(100)','','',''],['4','Số tín chỉ','HP_SoTC','int','','',''],['5','Loại học phần','HP_LoaiHP','int','1','','1 bắt buộc; 2 tự chọn'],['6','Số tiết lý thuyết','HP_LyThuyet','int','0','',''],['7','Số tiết thực hành','HP_ThucHanh','int','0','',''],['8','Số tiết bài tập','HP_BaiTap','int','0','',''],['9','Số tiết đồ án','HP_DoAn','int','0','',''],['10','Mô tả thêm','HP_MoTa','nvarchar(255)','','','']],[.38,1.2,1.1,1.0,.72,.7,1.3],9)
add_caption('Bảng 2.1. Bảng lưu trữ thông tin học phần')
add_head('2.2.3. Quy trình quản lý học phần',3)
add_body('Thêm mới học phần bắt đầu khi quản trị viên mở chức năng tương ứng và nhập các trường thông tin. Hệ thống kiểm tra dữ liệu hợp lệ trước khi lưu và cập nhật danh sách. Khi chỉnh sửa, quản trị viên chọn học phần cần cập nhật, thay đổi thông tin và lưu lại. Khi xóa, hệ thống hiển thị học phần được chọn để người quản trị xác nhận thao tác.')
add_head('2.2.4. Thiết kế quy trình nghiệp vụ',3)
add_body('Quy trình bắt đầu bằng việc truy vấn và hiển thị danh sách học phần. Quản trị viên chọn thêm, sửa hoặc xóa. Với thao tác thêm và sửa, hệ thống hiển thị biểu mẫu; sau khi dữ liệu được kiểm tra, cơ sở dữ liệu được cập nhật và danh sách mới được tải lại. Hình 2.2 thể hiện luồng tương tác quản lý học phần.')
add_figure('source_p16_0_Image129.jpg','Hình 2.2. Biểu đồ tuần tự quản lý học phần',5.7)
add_head('2.2.5. Thiết kế giao diện quản lý học phần',3)
add_body('Giao diện quản lý gồm thanh điều hướng chức năng và khu vực hiển thị danh sách. Các trường chính gồm mã học phần, tên học phần, số tín chỉ và thông tin liên quan. Các thao tác thêm, sửa và xóa được đặt cạnh danh sách để người quản trị cập nhật dữ liệu.')
add_figure('source_p17_0_Image131.png','Hình 2.3. Giao diện mẫu danh sách học phần',5.8)
add_head('2.3. Sprint 2: Quản lý thông tin lớp học phần',2)
add_head('2.3.1. Phạm vi quản lý',3)
add_body('Sprint 2 được lên kế hoạch từ ngày 17/10/2024 đến ngày 24/10/2024. Phạm vi quản lý lớp học phần gồm mã lớp, tên lớp, học phần, giảng viên phụ trách, năm học, học kỳ và số lượng sinh viên. Các thao tác quản lý được tổ chức tương tự dữ liệu học phần: hiển thị danh sách, tiếp nhận thông tin lớp, cập nhật khi thay đổi và loại bỏ dữ liệu không còn sử dụng theo quy trình quản lý.')
add_head('2.3.2. Quan hệ với các chức năng khác',3)
add_body('Lớp học phần liên kết học phần với giảng viên và nhóm sinh viên trong một kỳ học. Thông tin này hỗ trợ xác định đối tượng dự thi, gắn bài thi với lớp phù hợp và phân tích kết quả theo lớp hoặc học phần.')

add_head('CHƯƠNG 3. XÂY DỰNG HỆ THỐNG THI TRẮC NGHIỆM TRỰC TUYẾN',1)
add_body('Chương 3 trình bày môi trường và công cụ phát triển, cách tổ chức công việc, cùng các nội dung xây dựng và kiểm thử chức năng. Phạm vi mô tả tập trung vào quản lý học phần, là chức năng có ví dụ về dữ liệu, mã nguồn, giao diện và kiểm thử trong tài liệu dự án.')
add_head('3.1. Môi trường phát triển',2)
add_head('3.1.1. Công nghệ và công cụ',3)
add_body('Nhóm sử dụng PHP và MySQL để xây dựng hệ thống. Visual Studio Code hỗ trợ viết và chỉnh sửa mã nguồn; XAMPP cung cấp môi trường máy chủ cục bộ gồm Apache, PHP và MySQL; Trello được dùng để theo dõi nhiệm vụ trong sprint. Figma hỗ trợ thiết kế giao diện, Visual Paradigm Online hỗ trợ mô hình hóa UML, còn GitHub dùng để lưu trữ và quản lý phiên bản mã nguồn.')
add_head('3.1.2. Lựa chọn giao diện',3)
add_body('Giao diện quản trị viên được tham khảo từ mẫu NiceAdmin của BootstrapMade. Mẫu Stocker từ ThemeWagon được lựa chọn cho khu vực giảng viên và sinh viên. Hai mẫu giao diện cung cấp các thành phần bảng biểu, biểu mẫu và vùng hiển thị dữ liệu có thể tùy chỉnh theo chức năng của hệ thống.')
add_figure('source_p19_0_Image135.jpg','Hình 3.1. Giao diện mẫu dành cho quản trị viên',5.7)
add_figure('source_p20_0_Image137.jpg','Hình 3.2. Giao diện mẫu dành cho giảng viên và sinh viên',5.7)
add_head('3.2. Quản lý dự án trên Trello',2)
add_body('Nhóm tổ chức công việc theo bảng, danh sách và thẻ. Mỗi sprint có các nhóm việc đã hoàn thành, đang thực hiện và cần làm. Thẻ công việc ghi tên nhiệm vụ, người phụ trách, thời hạn và mô tả; thành viên cập nhật tiến độ và minh chứng trong phần bình luận. Hình 3.3 là ảnh minh họa công cụ Trello được sử dụng trong dự án.')
add_figure('source_p21_0_Image141.png','Hình 3.3. Công cụ quản lý công việc Trello',5.8)
add_head('3.3. Xây dựng chức năng quản lý thông tin học phần',2)
add_head('3.3.1. Xử lý thêm học phần',3)
add_body('Đoạn mã minh họa sử dụng PHP để nhận dữ liệu từ biểu mẫu, kiểm tra tên học phần và số tín chỉ, sau đó gửi lệnh thêm dữ liệu vào bảng môn học. Nếu dữ liệu bắt buộc còn thiếu hoặc số tín chỉ không phải số, hệ thống ghi nhận lỗi và không thực hiện thao tác lưu. Sau khi thêm thành công, trình duyệt được chuyển về danh sách.')
code = [
'include "data.php";', '$errors = [];', 'if (isset($_POST["btn"])) {', '    $tenmonhoc = $_POST["tenmonhoc"];', '    $mota = $_POST["mota"];', '    $sotc = $_POST["sotc"];', '    if (empty($tenmonhoc)) {', '        $errors["tenmonhoc"] = "Tên môn học không được để trống";', '    }', '    if ($sotc == "") {', '        $errors["sotc"] = "Số tín chỉ không được để trống";', '    }', '    if (!empty($sotc) && !is_numeric($sotc)) {', '        $errors["sotc"] = "Số tín chỉ phải là một số.";', '    }', '    if (empty($errors)) {', '        $sql = "insert into MonHoc(TenMonHoc, SoTC, MoTa)', '                values(\'$tenmonhoc\', \'$sotc\', \'$mota\')";', '        mysqli_query($conn, $sql);', '        header("Location: ThemMHCT.php");', '    }', '}']
for line in code:
    p=doc.add_paragraph(); p.paragraph_format.left_indent=Inches(.35); p.paragraph_format.first_line_indent=Inches(0); p.paragraph_format.line_spacing=1.0; p.paragraph_format.space_after=Pt(0)
    r=p.add_run(line); r.font.name='Consolas'; r.font.size=Pt(9)
add_caption('Hình 3.4. Đoạn mã thêm học phần')
add_head('3.3.2. Giao diện quản lý học phần',3)
add_body('Danh sách học phần trình bày mã, tên, số tín chỉ và mô tả. Quản trị viên có thể mở biểu mẫu thêm mới, chọn một dòng để chỉnh sửa hoặc xóa sau khi xác nhận. Dữ liệu giao diện được liên kết với bảng học phần đã mô tả ở Chương 2.')
add_figure('source_p23_0_Image149.jpg','Hình 3.5. Giao diện quản lý danh sách học phần',5.8)
add_head('3.3.3. Kiểm thử chức năng quản lý học phần',3)
add_body('Kiểm thử bao gồm hiển thị giao diện, dữ liệu hợp lệ, dữ liệu thiếu và các nút thao tác. Kết quả ghi nhận một số lỗi căn chỉnh nhãn và kiểm tra dữ liệu rỗng; sau khi bổ sung thông báo và chặn dữ liệu thiếu, các trường hợp tương ứng được đánh dấu thành công.')
add_table(['Nhóm kiểm thử','Trường hợp','Kết quả ghi nhận','Trạng thái'],[
['Giao diện','Kiểu chữ, màu sắc, căn chỉnh nhãn','Căn lề nhãn chưa đúng mô tả Figma','Cần chỉnh sửa'],
['Giao diện','Khoảng cách và biểu tượng','Đúng mô tả giao diện','Thành công'],
['Giao diện','Nút thao tác và chuyển màn hình','Chuyển đến đúng màn hình','Thành công'],
['Dữ liệu','Nhập đủ mã, tên, số tín chỉ, loại và thông tin khác','Dữ liệu được thêm vào bảng','Thành công'],
['Dữ liệu','Bỏ trống trường bắt buộc và lưu','Ban đầu dữ liệu rỗng vẫn được thêm; cần kiểm tra lại','Lỗi cần sửa'],
['Dữ liệu','Bỏ trống sau khi bổ sung kiểm tra','Hiển thị thông báo và không lưu dữ liệu','Thành công'],
['Chức năng','Thêm học phần','Học phần mới xuất hiện trong bảng','Thành công'],
['Chức năng','Sửa và xóa học phần','Thực hiện thao tác trên học phần đã chọn','—']],[1.0,1.7,2.8,1.0],9)
add_caption('Bảng 3.1. Kiểm thử chức năng quản lý thông tin học phần')
add_head('3.4. Xây dựng chức năng quản lý lớp học phần',2)
add_head('3.4.1. Phạm vi chức năng',3)
add_body('Chức năng lớp học phần lưu và hiển thị thông tin lớp gắn với học phần, giảng viên, năm học, học kỳ và sĩ số. Quy trình quản lý gồm xem danh sách, tiếp nhận thông tin lớp và cập nhật dữ liệu khi có thay đổi, giúp duy trì thông tin lớp phục vụ tổ chức bài thi.')

add_head('TÀI LIỆU THAM KHẢO',1)
refs=[
'[1] Lê Văn Phùng, Kỹ nghệ phần mềm, NXB Thông tin và Truyền thông, 2014.',
'[2] Lê Văn Phùng, Lê Hương Giang, Kỹ nghệ phần mềm nâng cao, NXB Thông tin và Truyền thông, 2015.',
'[3] Đoàn Văn Ban, Nguyễn Thị Tĩnh, Giáo trình phân tích thiết kế hệ thống hướng đối tượng bằng UML, NXB Đại học Sư phạm, 2011.',
'[4] Nguyễn Văn Ba, Phân tích và thiết kế hệ thống thông tin, NXB Đại học Quốc gia Hà Nội, 2002.',
'[5] Vũ Thanh Lịch, PHP và MySQL căn bản, NXB Lao Động - Xã Hội, 2019.',
'[6] Nguyễn Phú Thịnh, Lập trình PHP cơ bản và nâng cao, NXB Hồng Đức, 2018.',
'[7] Nguyễn Đức Mạnh, Học lập trình web với PHP và MySQL, NXB Giao Thông Vận Tải, 2017.',
'[8] Ian Sommerville, Software Engineering, Ninth Edition, Addison-Wesley, 2011.',
'[9] Scott Tilley, Harry J. Rosenblatt, Systems Analysis and Design, Shelly Cashman Series, 11th Edition, 2016.'
]
for text in refs:
    p=doc.add_paragraph(text); p.paragraph_format.first_line_indent=Inches(-.3); p.paragraph_format.left_indent=Inches(.3); p.paragraph_format.line_spacing=1.15

# Request Word to refresh the automatic table of contents when opened.
settings=doc.settings._element
upd=OxmlElement('w:updateFields'); upd.set(qn('w:val'),'true'); settings.append(upd)
doc.core_properties.title='Đồ án học phần Công nghệ phần mềm - Hệ thống thi trắc nghiệm trực tuyến'
doc.core_properties.subject='Phân tích, thiết kế và xây dựng hệ thống thi trắc nghiệm trực tuyến'
doc.core_properties.author='Nhóm 07'
doc.save(str(OUT))
print(OUT)
print('template_sha256',hashlib.sha256(TEMPLATE.read_bytes()).hexdigest())
