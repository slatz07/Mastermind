# Testing Mastermind

Run **tools/verify.ps1** from the source tree on Windows x64 with the .NET 10 SDK. It restores packages, builds Release, runs the test assembly and launches WPF in a fresh directory under **artifacts**. Each run has its own database and assets. A failed stage returns an error. The live Office check is opt-in.

```powershell
.\tools\verify.ps1
.\tools\verify.ps1 -Office
```

The core tests use MSTest assertions. The included runner executes the same test methods on machines where the Visual Studio test platform's loopback transport is restricted. The desktop check uses the real main window, dialogs, view model, SQLite store and renderer. Each run saves a workspace preview and test exports to its output directory.

## Local run on December 17, 2026

The 0.5.0 Windows x64 Release build completed with zero warnings and errors. All 21 core and integration tests, 180 desktop checks including Word and Windows OCR, and two PowerPoint checks passed. Twelve software captures of the 1,200-card board took 287 ms on this machine.

## Local run on December 16, 2026

The 0.4.0 Windows x64 Release build completed with zero warnings and errors. All 21 core and integration tests, 100 desktop checks including Word, and two PowerPoint checks passed. Twelve software captures of the 1,200-card board took 378 ms on this machine.

## Earlier runs on December 15, 2026

The 0.3.0 Windows x64 Release build completed with zero warnings and errors. All 18 core and integration tests, 78 desktop checks including Word, and two PowerPoint checks passed. Twelve software captures of the 1,200-card board took 313 ms on this machine.

The 0.2.0 Windows x64 Release build completed with zero warnings and errors. All 16 core and integration tests, 52 desktop checks including Word, and two PowerPoint checks passed. The desktop run used a separate workspace and rendered the new themes, Midnight settings, the properties and Slice dialogs, and PDF and Word board exports.

## Earlier run on November 24, 2026

The Windows x64 Release build completed with zero warnings and errors. All 13 automated core and integration tests and all 19 desktop checks passed. Twelve software captures of the large board took 539 ms on this machine. An independent PowerPoint parser read the editable text and speaker notes in the selected order from the PDF-backed export.

The packaged executable opened the sample on a fresh workspace and closed normally twice. SQLite's integrity check passed after each launch and all eight card identities persisted across the restart. The separate live Office check reached activation and Windows returned access denied.

## Acceptance coverage

| Behavior | Verification |
| --- | --- |
| Canvas selection | Check colored group locking, the movement grip and direct child hits. Draw a concave lasso, omit hidden cards, add to a selection, cancel a gesture and distinguish a right-click from a right-drag. |
| Stamps | Check all six shapes, Hollow and Full, corner resizing, color controls, board snapshots and Undo. |
| Highlighting | Verify PDF page and slice word positions, Windows OCR when English is installed, forward and backward selection, colors, clearing, Undo, resizing, saving and the full-size viewer. |
| Appearances | Check the 14 selector entries, theme migration, persisted IDs, logo colors and readable foreground/background contrast. Capture each palette. |
| Import slide count, notes and aspect | Read the included three-slide deck with original source pixels. Import the two-slide editable deck with the paired PDF and inspect two independent colors and 1920 × 1080 dimensions. A wrong page count is rejected. |
| Pins, strings, movement and grouping | Move overlapping group/member selections once, resize a pinned card, collapse and expand its group, and verify the normalized pin and original string endpoint. |
| Connections | Check the original String geometry, saved pins and edge anchors separately from Connection shapes. Sample bottom stems and verify that a slide covers each connection on the canvas and in exports. |
| Group navigation | Verify that sidebar nesting and fitting preserve coordinates, sizes and layers. Reject cycles, reveal a group under a collapsed parent during filtering and isolation, and fit a 25,000-unit-wide group. |
| Elements | Check continuous numbering, exit, editing, cancellation and undo. Measure text inside small and large text cards and portals. Attach two files to an isolated group and undo them together. |
| Boards and portals | Reorder subboards, overlap groups and portals, verify click order, rename a portal from its context menu and check the destination and undo history. |
| Clipboard | Use in-memory Windows data objects to exercise PNG, JPEG, DIB, bitmap fallback, transparency, HTML and URL combinations, competing card copies and undo. These checks keep the system clipboard untouched. |
| Refresh and source identity | Reorder, add and remove slides. Preserve notes, custom titles and graph endpoints. Archive or explicitly accept a reused slide ID. Refresh a partial copy without adding an entire deck or resurrecting a manually removed card. |
| Hierarchy and history | Reject a parent cycle. Duplicate a nested branch with fresh IDs, open a portal, return with Back, and undo and redo an edit from the toolbar. |
| Persistence and recovery | Reopen the same graph from SQLite, reject a stale writer, round-trip a portable archive, repair damaged cached bytes, reject a corrupt archive before accepting assets, and check that failed or cancelled imports preserve saved state. |
| Editable export and notes | Compose slides from two source packages with native text, repeated steps and edited speaker notes. Verify order and source bytes. A notes-only copy retains unrelated original parts and can add a previously missing notes page. |
| Real UI | Open the first-run board, zoom, switch to outline, use the add-note dialog, edit a slide annotation, navigate a portal, open presentation paths and check autosave. |
| Board tools | Check menu order, connection geometry and orientation, numbering after reset and reload, group isolation, tie removal, inline renaming, text formatting, color synchronization and dark settings. |
| Documents | Import individual PDF pages and paginated TXT, check selection and open space, then slice text, compare pixel heights and confirm exact Undo, Redo, pin and path recovery. Round-trip board exports and verify isolated portal handling. |
| PDF rendering | Check the thumbnail and detailed preview of a PDF attachment. Resize and zoom the viewer, measure scroll extents, render a nested slice at double resolution and confirm older slices retain their saved crop. |
| Large boards | Query a spatial index with 10,000 items. Pan a real canvas containing 1,200 cards and 1,199 strings through twelve software-captured frames. The harness reports elapsed time for the current machine. |
| Package | The ZIP script checks for the app, native dependencies, documentation, sources and samples. For the local release, also extract the ZIP and launch the executable against a new workspace. |

## Native Office gate

The opt-in **-Office** checks require desktop Word and PowerPoint through COM in the signed-in Windows session. The Word check imports a two-page document with a comment anchored only to page two, checks the original bytes and opens a Word board export. The PowerPoint check opens the editable sample, renders native slide content, checks preview dimensions and original file bytes, then reopens and renders a newly exported presentation. The PDF-backed tests exercise the editable import/export path independently.

For a legacy compatibility pass, open a test deck in PowerPoint, save a disposable PowerPoint 97–2003 copy, and import that .ppt. Check slide count, speaker notes and charts, reorder slides in a copy, then refresh the board. On a machine with different fonts or display scaling, inspect the exported editable deck in PowerPoint and compare it with its original.

## Sample workspace

**Samples/Working-memory.mindboard** contains the example boards and their assets. Its source path is relative so the app can reconnect it to the included sample. The two-slide PDF exercise can be regenerated with **tools/make_import_sample.py**. **tools/make_sample.py** regenerates the three-slide image deck. To regenerate the portable workspace after building the desktop checks, run the following from the source root.

```powershell
dotnet tests/Mastermind.DesktopChecks/bin/Release/net10.0-windows10.0.19041.0/Mastermind.DesktopChecks.dll --workspace artifacts/sample-build --make-sample samples/Working-memory.mindboard
```
