from docx import Document
from docx.shared import Inches, Pt, Cm
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from pathlib import Path
import shutil, re

src = Path(r'C:\Users\NB MANH\Downloads\Đồ án chuyên ngành-Nguyễn Bá Mạnh.docx')
out = Path(r'D:\đồ án thực tập chuyên ngành\Báo cáo đồ án chuyên ngành - PhoneStore.docx')
shutil.copy2(src, out)
doc = Document(out)

# Page system: A4 and 1-inch margins, matching the presentation guide.
for sec in doc.sections:
    sec.page_width = Cm(21)
    sec.page_height = Cm(29.7)
    sec.top_margin = Inches(1)
    sec.bottom_margin = Inches(1)
    sec.left_margin = Inches(1)
    sec.right_margin = Inches(1)

# Apply the presentation guide's type hierarchy.
def set_style_font(style, size, bold=None, italic=None):
    style.font.name = 'Times New Roman'
    style.font.size = Pt(size)
    if bold is not None: style.font.bold = bold
    if italic is not None: style.font.italic = italic
    style._element.rPr.rFonts.set(qn('w:eastAsia'), 'Times New Roman')

normal = doc.styles['Normal']
set_style_font(normal, 14)
normal.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
normal.paragraph_format.line_spacing = 1.5
normal.paragraph_format.space_before = Pt(0)
normal.paragraph_format.space_after = Pt(0)
normal.paragraph_format.first_line_indent = Cm(1)

for name, size, bold, italic, align, before, after in [
    ('Heading 1', 14, True, False, WD_ALIGN_PARAGRAPH.CENTER, 12, 12),
    ('Heading 2', 14, True, False, WD_ALIGN_PARAGRAPH.LEFT, 12, 6),
    ('Heading 3', 14, True, True, WD_ALIGN_PARAGRAPH.LEFT, 6, 6),
    ('Heading 4', 14, False, True, WD_ALIGN_PARAGRAPH.LEFT, 6, 6),
]:
    st = doc.styles[name]
    set_style_font(st, size, bold, italic)
    st.paragraph_format.alignment = align
    st.paragraph_format.line_spacing = 1.2 if name in ('Heading 1','Heading 2') else 1.5
    st.paragraph_format.space_before = Pt(before)
    st.paragraph_format.space_after = Pt(after)
    st.paragraph_format.keep_with_next = True

# Retain every existing paragraph, table and image; normalize run fonts while preserving emphasis and sizes.
all_paras = list(doc.paragraphs)
for table in doc.tables:
    for row in table.rows:
        for cell in row.cells:
            all_paras.extend(cell.paragraphs)
for p in all_paras:
    for run in p.runs:
        run.font.name = 'Times New Roman'
        run._element.get_or_add_rPr().rFonts.set(qn('w:eastAsia'), 'Times New Roman')

# Cover block: follow the first reference's centered institution/title/student-information hierarchy.
cover_end = next((i for i,p in enumerate(doc.paragraphs) if p.text.strip().startswith('Nghệ An,')), 19)
for i,p in enumerate(doc.paragraphs[:cover_end+1]):
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.first_line_indent = Cm(0)
    p.paragraph_format.line_spacing = 1.0
    p.paragraph_format.space_before = Pt(0)
    p.paragraph_format.space_after = Pt(0)
    for r in p.runs:
        r.font.name = 'Times New Roman'
        r._element.get_or_add_rPr().rFonts.set(qn('w:eastAsia'), 'Times New Roman')
    text = p.text.strip()
    if text == '____________________________':
        p.text = 'KHOA CÔNG NGHỆ THÔNG TIN'
        for r in p.runs:
            r.font.name = 'Times New Roman'; r.font.size = Pt(13); r.bold = True
            r._element.get_or_add_rPr().rFonts.set(qn('w:eastAsia'), 'Times New Roman')
    elif text in ('TRƯỜNG ĐẠI HỌC VINH','VIỆN KỸ THUẬT VÀ CÔNG NGHỆ','KHOA CÔNG NGHỆ THÔNG TIN'):
        for r in p.runs: r.font.size = Pt(13); r.bold = True
    elif text.startswith(('ĐỒ ÁN HỌC PHẦN','ĐỒ ÁN CHUYÊN NGÀNH')):
        for r in p.runs: r.font.size = Pt(16); r.bold = True
    elif text.startswith(('THIẾT KẾ VÀ XÂY DỰNG WEBSITE','BÁN ĐIỆN THOẠI')):
        for r in p.runs: r.font.size = Pt(18); r.bold = True
    elif text.startswith('Nghệ An,'):
        for r in p.runs: r.font.size = Pt(13); r.bold = True

# Cover metadata table: keep its original values and table layout, with clean type and spacing.
for table in doc.tables[:1]:
    for row in table.rows:
        for cell in row.cells:
            for p in cell.paragraphs:
                p.paragraph_format.first_line_indent = Cm(0)
                p.paragraph_format.line_spacing = 1.0
                p.paragraph_format.space_after = Pt(2)
                for r in p.runs:
                    r.font.name = 'Times New Roman'
                    r._element.get_or_add_rPr().rFonts.set(qn('w:eastAsia'), 'Times New Roman')

# Normalize report body paragraphs and make chapter starts explicit page starts.
for p in doc.paragraphs:
    if p.style.name == 'Normal' and p not in doc.paragraphs[:cover_end+1]:
        p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
        p.paragraph_format.first_line_indent = Cm(1)
        p.paragraph_format.line_spacing = 1.5
    if p.style.name.startswith('Heading'):
        p.paragraph_format.keep_with_next = True
        p.paragraph_format.keep_together = True
        if p.text.strip().startswith(('CHƯƠNG 1.','CHƯƠNG 2.','CHƯƠNG 3.')):
            p.paragraph_format.page_break_before = True

# Match the conclusion structure in the first template and remove the source's inconsistent chapter numbering.
for p in doc.paragraphs:
    tx = p.text.strip()
    if tx == 'CHƯƠNG 4. KẾT LUẬN':
        p.text = 'KẾT LUẬN'
        p.style = doc.styles['Heading 1']
    elif tx == '4.1. Kết quả đạt được':
        p.text = '1. Kết quả đạt được'
        p.style = doc.styles['Heading 2']
    elif tx == '4.2. Hướng phát triển':
        p.text = '2. Hướng phát triển'
        p.style = doc.styles['Heading 2']

# Update the visible labels in the existing TOC while preserving its PAGEREF field structure.
for p in doc.paragraphs:
    if not p.style.name.lower().startswith('toc'):
        continue
    tx = p.text
    for old,new in [('CHƯƠNG 4. KẾT LUẬN','KẾT LUẬN'),('4.1. Kết quả đạt được','1. Kết quả đạt được'),('4.2. Hướng phát triển','2. Hướng phát triển')]:
        if tx.startswith(old):
            first_t = p._p.xpath('.//w:t')[0] if p._p.xpath('.//w:t') else None
            if first_t is not None:
                first_t.text = new + tx[len(old):len(old)+1] if tx[len(old):len(old)+1] == '\t' else new
            break

# Tables stay compact and readable; preserve cell layout and existing per-run sizes.
for table in doc.tables:
    for row in table.rows:
        for cell in row.cells:
            for p in cell.paragraphs:
                p.paragraph_format.first_line_indent = Cm(0)
                p.paragraph_format.line_spacing = 1.0

# Ask Word to refresh cross-references, page numbers, and generated lists on open.
settings = doc.settings._element
upd = settings.find(qn('w:updateFields'))
if upd is None:
    upd = OxmlElement('w:updateFields')
    settings.append(upd)
upd.set(qn('w:val'), 'true')

doc.core_properties.title = 'Đồ án chuyên ngành Thiết kế và xây dựng website bán điện thoại PhoneStore'
doc.core_properties.subject = 'Báo cáo đồ án chuyên ngành'
doc.save(out)
print(out)
print('paragraphs',len(doc.paragraphs),'tables',len(doc.tables),'images',len(doc.inline_shapes))
