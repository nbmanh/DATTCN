# Artifact contract for PhoneStore report

## References and evidence

- Cover and outline reference: `C:\Users\NB MANH\Downloads\Word\1.2.Mau-Bao-cao-do-an.docx`; SHA-256 `d81e1caea9875c211b19030079583fb2eb0d8e699f8b61b5d30f95a83c528d9c`; 9 pages, 1 section. Read-only inspection plus Word PDF export to `_word_reference_pdf/1.2.Mau-Bao-cao-do-an.pdf`.
- Formatting reference: `C:\Users\NB MANH\Downloads\Word\Mau-do-an-CNPM.docx`; SHA-256 `7e3e8290b5ade6e2a875088e4653be46761b32c922f810374f93c85fa2fbc58f`; 11 pages, 2 sections. Read-only inspection plus Word PDF export to `_word_reference_pdf/Mau-do-an-CNPM.pdf`.
- Content source: `C:\Users\NB MANH\Downloads\Đồ án chuyên ngành-Nguyễn Bá Mạnh.docx`; SHA-256 `2cb228b5326075ffd68a4edae1961f85434c366715f898cc711129dbf15fa191`; 61 pages, 1 section. Read-only inspection plus Word PDF export to `_word_reference_pdf/Đồ án chuyên ngành-Nguyễn Bá Mạnh.pdf`.
- `render_docx.py` could not render because bundled `soffice.exe` is not available in the loaded workspace dependencies. Word's headless COM export is the available rendering fallback for visual QA.

## Page system and structure

- A4 portrait; formatting reference uses 1-inch margins on all sides. Use this for the output.
- Cover: centered institution, unit, course/project type, project title, student/advisor information, and place/date. Keep data and existing cover imagery/table from the content source; use the cover hierarchy of reference 1.
- Front matter: retain Lời nói đầu, Lời cảm ơn, Mục lục, and Danh sách các hình from source. The first template uses a table of contents followed by the list of figures; retain that order from the source when editing its current ordering.
- Main outline: preserve the three substantive PhoneStore chapters from source. Present conclusion as standalone `KẾT LUẬN`, with numbered subsections, then `TÀI LIỆU THAM KHẢO`.
- Chapter headings begin on new pages. Existing screenshots, tables, cross-reference bookmarks, page-number fields, and body content are retained.

## Typography contract

- Body: Times New Roman 14 pt, justified, 1.5 line spacing, 1 cm first-line indent.
- Heading 1: Times New Roman 14 pt bold, centered, spacing 12 pt before/after.
- Heading 2: Times New Roman 14 pt bold, left aligned.
- Heading 3: Times New Roman 14 pt bold italic, left aligned.
- Heading 4: Times New Roman 14 pt italic, left aligned.
- Cover text: centered Times New Roman, institution at 13 pt, project type 16 pt, project title 18 pt, place/date 13 pt.
- Tables: retain original column layout and content; use Times New Roman and compact paragraph spacing.

## Slot map and edit scope

- Cover text and metadata table: retain original student/advisor facts; restyle and remove the underscore separator in favor of the unit line used by reference 1.
- Table of contents: preserve existing heading links and PAGEREF structure; correct conclusion labels and refresh page-reference fields.
- Chapter 1 through Chapter 3, figures, technical tables, references: preserve content and embedded media; normalize typography and A4 page system.
- Conclusion: match reference 1's standalone conclusion hierarchy and correct subsection numbering.
- No unsupported project facts or bibliography entries are to be added.

## Fidelity gates

- Confirm the three source hashes remain unchanged.
- Confirm output retains 28 tables and 19 inline images.
- Confirm A4 geometry, heading hierarchy, updated page fields, and every output page has no clipping, overlap, or broken table/image layout using Word PDF rendering and visual inspection.
