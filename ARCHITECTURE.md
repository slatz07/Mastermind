# Architecture

Mastermind is a local-first Windows x64 application. The UI uses WPF on .NET 10. No server or account participates in editing, import or export.

| Layer | Responsibilities |
| --- | --- |
| Mastermind.App | Startup and dependency wiring, WPF windows, workspace commands, navigation, accessibility, appearance, slide inspection and PDF previews. |
| Mastermind.App/Canvas | World-to-screen transforms, pointer capture, viewport selection, drawing, hit testing and the cached minimap. |
| Mastermind.Core | Workspace and graph models, stable identities, group containment, clipboard, undo history, layouts and source reconciliation. |
| Mastermind.Storage | SQLite records, revision checks, schema initialization, managed assets and portable archives. |
| Mastermind.PowerPoint | PresentationML metadata, local render-provider boundary, PowerPoint automation, editable path composition and notes-copy editing. |
| Mastermind.Tests / Mastermind.DesktopChecks | Domain and package round trips, local data integrity, actual WPF controls, rendering and an optional Office integration run. |

## Board and graph

A board stores its cards, strings, saved paths, next bubble number and camera. Projects, folders and boards form a parent-linked hierarchy. Portals point to board GUIDs. Each string endpoint has a card GUID and an optional pin GUID. Pins store normalized coordinates. A group member stores its parent group's GUID. Strings follow the nearest common group of their endpoints unless Edit Ties assigns or detaches them explicitly. Collapsing a group resolves external endpoints at drawing time and preserves the underlying relationships.

## Document slides and board exports

Document slides have a page record with a managed source file and page comments, separate from PowerPoint source identity. A dedicated STA worker renders PDFs with PDFium, paginates plain text with WPF, and uses desktop Word to export final pages from a temporary read-only copy. Word comment ranges are mapped to physical page numbers. A slice replaces one card with ordered crops in a single history edit. The first crop keeps the original identifier, pin endpoints follow the relevant crop, and paths expand each occurrence in order.

Native board export constructs a validated workspace limited to the selected board and optionally its portal destinations. PDF and DOCX use an offscreen rendering of the complete layout with the current theme and collapse state. The PDF embeds a JPEG image. The Word file is an Open XML package with an inline PNG and a board title.

The renderer indexes card and connection bounds in spatial bins. A viewport query drives drawing. A 96-entry thumbnail cache bounds image memory, while full previews are opened in the inspector. The minimap caches a simplified drawing. Portals use the same drawing routine for destination previews. Native WPF drawing was chosen to integrate input, DPI and accessibility controls with one rendering stack.

## Persistence and recovery

Schema version 1 stores workspace headers, nodes, cards, strings and presentation sources as ordered, typed records. Node data includes its camera and paths. Card data includes pins, group membership, notes, tags and attachment references. New optional JSON fields use defaults when reopening earlier records. Database startup initializes new stores transactionally and rejects a newer schema version.

The view model debounces autosave and serializes writers. Each save writes changed rows and advances a revision in one SQLite transaction. The WAL journal provides recovery for committed transactions. A stale writer receives a conflict message and can save its open edits as a portable copy.

Assets are named by their SHA-256 and extension. Each slide retains its immutable source package, full preview and thumbnail. Portable archives store the workspace metadata and referenced assets. Restore verifies every entry before importing any asset, can repair a damaged cached copy, and commits the replacement before switching the active view. Export stages files before replacing the chosen destination.

## PowerPoint and PDF

PowerPoint imports run on a dedicated STA worker. Native Office rendering opens a temporary read-only copy with programmatic macros disabled and restores the prior Office security setting. The embedded-image provider recognizes opaque, full-frame JPEGs meeting its shape and aspect checks. It can extract the source pixels directly. A user-selected PDF supplies an additional offline preview provider. PDFium reads mapped local files and serializes native calls. Its x64 DLL and complete upstream build notices are included. [PowerPoint automation settings](https://learn.microsoft.com/office/vba/api/powerpoint.application.automationsecurity) · [PDFium public API](https://pdfium.googlesource.com/pdfium/+/main/public/fpdfview.h)

Refresh uses source creation IDs where available and presentation slide IDs otherwise. It distinguishes full imports from copied subsets, retains archived versions and prompts on ambiguous replacements. Original titles are recorded independently of card titles. Notes-only copies patch the affected notes, relationships and content types in a copy of the source package.

Editable path export assigns each slide occurrence a new identity, remaps package relationships and copies dependent resources from their originating source. It handles cycles in the master/layout dependency graph and separates similarly named resources across decks. Unsupported combinations return an explanation. Image-based export uses the high-resolution previews.

## Dependency decisions

WPF's drawing surface provides the required canvas without a second graphics framework. PresentationML work uses bounded XML and ZIP readers for the supported subset. The locally available test stack was MSTest, which also supports a direct in-process runner. A built-in Windows PDF rendering path produced correct pixels but repeatedly failed at process shutdown in testing. The shipped PDFium path completed the same checks and exited normally. The SQLite packages, rendering binary, source attribution and licenses are listed in **THIRD_PARTY_NOTICES.md**.

