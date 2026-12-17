# Known limitations

| Area | Current behavior |
| --- | --- |
| Windows and Office | The packaged app targets Windows x64. Native PowerPoint rendering and legacy conversion need desktop PowerPoint. DOCX import requires desktop Word in an interactive session. PDF and TXT import and board export run without Office. |
| Document pages | Pages and slices are images. Word comments belong to the source page and stay available on its slices. Document slides can use image-based presentation export. |
| Highlighting | Selection snaps to recognized words. Image-based slides use installed Windows OCR languages. Recognition and reading order can vary with image clarity, typeface and columns. Highlights belong to the board and stay at their original relative positions if a presentation refresh moves the text. They appear in board exports and leave the original files and presentation paths unchanged. |
| Board snapshots | PDF and Word show a single image of the board. Large layouts scale to at most 6,500 pixels on either side and 24 megapixels total. Use the native board file for editable objects and full-size slide previews. |
| Renderers | The bundled sample and supported full-frame JPEG decks work directly. A matching slide-sized PDF provides previews for a general editable .pptx without Office. Automatic LibreOffice conversion is outside this release. |
| Matching a PDF | Page count and dimensions are checked. Two PDFs can have the same count and dimensions. Choose the PDF exported from the same version and in the same order. |
| PDF zoom | Previews use up to 8,192 pixels per side and 16 megapixels per page. Slices made before 0.3 retain their saved image resolution because the original crop coordinates were not stored. |
| PowerPoint fidelity | Previews are static. Fonts and installed Office features affect native rendering. Embedded video playback, animations and editing slide shapes inside Mastermind are outside the board inspector. |
| Editable paths | Mixed page sizes, conflicting custom table style sets, embedded fonts, unsupported notes placeholders, interactive controls or links to excluded slides can require image-based export. The path exporter uses the first applicable notes master. Review presentations with advanced Office extensions in PowerPoint. |
| Source and notes | Edits can be written to a new presentation copy. Source monitoring reports local changes while the window is active. Refresh is initiated by the user. A new PDF is needed when using PDF-backed previews after a source change. |
| History and collaboration | Undo history is scoped to the current session and retains up to 40 edits. Concurrent writers are detected by revision. The app is designed for one editor per workspace directory. |
| Storage | Source versions and orphaned assets can remain in the live asset directory after undo, delete or cancelled imports. A portable backup includes only referenced assets. Generic attachments are saved on request. Protected PDFs can be stored with file metadata. |
| Release qualification | The ZIP is unsigned. Clean-machine installation, broader screen-reader and multi-DPI testing, and visual review of representative Office-heavy decks remain public-release checks. |
