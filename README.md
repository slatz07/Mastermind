# Mastermind

Mastermind is a Windows desktop workspace for organizing slides, documents and notes. Import a lecture, connect related pages and export a board or a chosen presentation sequence. Your boards, speaker-note edits, attachments and source snapshots stay on your computer.

## Open the app

Download **Mastermind-Setup.exe** for Windows x64 and double-click it. The installer includes the .NET Desktop Runtime and adds Mastermind to the Start menu. Open **Settings** to see the installed version or select **Check for updates**. Mastermind also checks on startup and every 12 hours while open. Select the update button to download the new version, save the workspace and restart. [Download the latest installer](https://github.com/slatz07/Mastermind/releases/latest/download/Mastermind-Setup.exe)

If you previously used the ZIP, close that copy and open Mastermind from the Start menu after installing. Both editions use the same workspace in `%LOCALAPPDATA%\Mastermind`.

### Portable ZIP

Extract the entire Windows x64 ZIP and open **Mastermind.exe**. The standard package uses the **.NET 10 Desktop Runtime (x64)**. A package with `-standalone` in its name includes the runtime. The first launch opens the **Working memory** sample board. [Microsoft .NET 10 downloads](https://dotnet.microsoft.com/download/dotnet/10.0)

The sample includes three slides, a magnetic group, a sticky note, a nested reading board and a saved presentation path. Double-click the **Reading notes** portal to visit the nested board. Use **Alt+Left** to return. Choose **Workspace → New project** to start your own.

## Import a presentation

1. Choose **Import → Import Slides** or drop a `.pptx` or `.ppt` onto the canvas.
2. Choose a grid, horizontal or vertical timeline, or stack. Select an expanded group first to place slides inside it. Adjust card width, spacing and columns before importing.
3. Desktop PowerPoint can render native shapes, tables, charts and text. Legacy `.ppt` conversion also uses desktop PowerPoint. The bundled Working memory deck contains original full-slide images and opens directly.
4. For a `.pptx` with a matching PDF, select **Use a matching PDF export for slide previews**. Supply one page per slide, including hidden slides, in the original order. Mastermind checks page count and proportions. The PDF supplies the visuals. Slide IDs, editable content and speaker notes come from the PowerPoint file.

To try the PDF route, use **Samples/Recall-cues.pptx** with **Samples/Recall-cues.pdf**. Open **Presentation paths**, add *Recall* followed by *Cue*, and choose **Export editable .pptx**. The new deck contains editable text in the order you chose.

## Import and slice documents

Choose **Import → Import PDF or DOCX** for one slide per page. DOCX import uses desktop Microsoft Word to paginate a read-only copy. **View Slide** displays the page with its comments alongside it. Choose **Import → Import TXT** for plain text. Long text flows onto additional pages.

PDF pages fit the available space on the board and in **View Slide**. Zooming in renders more detail from the saved PDF. Use **Fit preview** to return to the whole page.

New slides appear in nearby open space. Drag any selected slide to move the entire batch. To split a page, right-click it and choose **Slice**, or use the **Details Dashboard**. Click to place one or more horizontal cuts and click a line again to remove it. Choose **Slice** to make individual slides. **Ctrl+Z** restores the original page, pins, strings and presentation paths in one step.

## Highlight slide text

Select a slide and choose **Highlight Text** in the **Details Dashboard** or in **View Slide**. Drag from the first word to the last. Choose **Neon Yellow** (the default) or **Neon Green**. Keep dragging across other passages to add marks, then choose **Done Highlighting** or press Escape.

Mastermind uses embedded text on imported PDF pages where available. On image-based slides it reads the rendered page locally with Windows text recognition. Each mark stays aligned as you zoom, resize or slice the page. Use **Clear highlights** to remove the marks on one slide or **Ctrl+Z** on the board to undo a single change.

## Organize a board

| Action | Control |
| --- | --- |
| Navigate and move | **Hand** is the default. Drag blank space to pan or drag a card to move it. Ctrl-click or Shift-click extends the selection. Choose **Select** to draw a selection rectangle. |
| Lasso items | Right-drag around the centers of the items you want. Release to close the loop. You can also choose **Lasso** and left-drag. Hold Shift or Ctrl to add to the selection. A short right-click opens the usual menu. |
| Rename a board | Click its title above the toolbar. Press Enter or click away to save. Escape cancels. |
| Resize or layer | Drag the lower-right handle. Right-click for layer order, duplicate or fit selection. |
| Draw a string | Choose **String** and click two cards or pins. Strings follow the card edges or the exact pins you choose with **Elements → Pin**. Edit the line, sag, color and label from the **Details Dashboard**. |
| Connect slides or groups | Under **Connection**, **Curve**, **Bracket** and **Brace / Curly Bracket** attach at each bottom center. Click the shape name for horizontal or use its submenu for either orientation. **Arrow** can attach to an edge or a pin. Connection previews and finished lines pass under slides. |
| Follow a relationship | Select a connected card and choose **Isolate connections** for direct neighbors, two levels or the connected cluster. Escape exits. |
| Move a group | Drag the six dots beside the group name to move the group and its members. Dragging the colored background leaves everything in place. Drag individual cards to move them or drop them into a group. Alt-drag temporarily disables snapping and membership changes. |
| Stamp the board | Choose **Connection → Stamp**. Keep **Hollow** or choose **Full**, pick a shape and click on the board. Drag any corner to resize. Right-click **Edit Properties** to change fill or color using the swatches, color wheel or HEX field. |
| Navigate groups | Click a group on the board or its name under **Groups** to fit it in view. The sidebar also lists hidden groups. Selecting one reveals it and expands its parents. Double-click a group on the board to collapse or expand it. |
| Nest groups | Drag one name onto another under **Groups** to change membership and keep all positions and sizes. On the canvas, drag a group fully inside a larger one to nest it. Partially overlapping groups can stay independent. |
| Manage group contents | Right-click a group to isolate it, edit properties or choose **Edit Ties**. Uncheck the members filter to find items outside the group. **Remove from group** detaches items. **Cut All Ties** deletes strings owned by the group and its subgroups when you save. Escape exits isolation. |
| Add elements | Use **Elements** for text cards, number bubbles, sticky notes, web links, portals, pins and files. Right-click a text card or note to edit text, font size and color. Text cards and portals scale their text proportionally as you enlarge or shrink them. |
| Place numbers | Choose **Elements → Number Bubble** once. Each click places the next number shown in the toolbar. Choose **Exit Number Bubbles** or press Escape to return to Hand. |
| Stack and rename portals | Drag a portal over another to place it on top. Right-click and choose **Edit Board Portal Properties** to change **Board Portal name**. The linked board keeps its own name. |
| Paste an image | Choose **Copy image** in your browser and press **Ctrl+V** on the board. Mastermind stores a local copy. Copying cards inside Mastermind takes priority over an older image and leaves the Windows clipboard untouched. |
| Edit a number | Click a number bubble, type a whole number and press Enter or click away. Escape cancels. Editing one bubble preserves the sequence. Right-click and choose **Reset** to restart the next number at 1 on this board. |
| Attach files | Choose **Elements → Attach Files…** to select one or more local files. You can also use **Workspace → Attach image or file** or drop files on the board. Attaching a PDF stores one copy with a first-page preview. Use **Import** for individual pages. |
| Organize the hierarchy | Use the sidebar **+** or a node's context menu for projects, folders and boards. Drop a board or folder near a row's upper or lower edge to place it above or below that row. Drop in the middle to nest it. |
| Tag and search | Enter comma-separated tags in **Edit properties**. Use `Cognition > Memory` for nested tags. Click one or more tags to highlight matches. Settings can hide unmatched cards. |
| Use the outline | **Outline** shows the project hierarchy, cards and groups. Double-click or press Enter to open an item. F2 edits the selected item. |

## Appearance

Open **Settings → Appearance** to choose Paper, Corporate, Cherry Chocolate, Midnight, Galaxy, Cork, Blackboard, Glass, Ruby, Sapphire, Emerald, Bubblegum, Mint Chocolate or Lavender. Existing workspaces keep their previous colors. The former Midnight palette is now **Cherry Chocolate** and the former Blackboard palette is **Emerald**.

## View, refresh and export

**Export** sits below **Import**. A native `.mindboard` stores the active board and its assets. If it contains portals, choose whether to include boards reachable through them. Use **Workspace → Restore backup** to load the file into a separate workspace or replace the current one after a recovery copy is saved.

**PDF** and **Word** create a single-page image of the board layout, including cards outside the viewport. Collapsed groups remain collapsed. Temporary filters, selection outlines and isolation are omitted. Word export works without Office.

Double-click a slide to zoom, pan, read the original notes and edit speaker notes or workspace annotations. **Save presentation copy with notes** applies the edits from that board to a copy of the source version. Workspace annotations stay on the board.

Choose **Workspace → Refresh source** after editing a deck. Mastermind updates matched cards across boards, retains their layout and strings, and keeps removed slides as archived cards. When identity is uncertain, choose a replacement in **Match changed slides** or keep the old card archived. A moved source can be located again. Enable change notifications in **Settings**.

**Presentation paths** stores multiple sequences per board. Add a starting slide, select a step, and enable **Follow strings from selected step** to choose a connected slide. A path can revisit slides. Move, remove or preview steps before exporting. **Export editable .pptx** copies supported native slide parts. **Export images** creates slides from the managed previews and includes speaker notes. See **KNOWN_ISSUES.md** for export boundaries.

## Save and recover

Mastermind autosaves to `%LOCALAPPDATA%\Mastermind`. The folder contains `mastermind.db`, an `assets` directory and a diagnostic log. Keep the database and assets together.

**Workspace → Back up workspace** creates a portable `.mindboard` containing all projects and referenced assets. **Restore backup** validates its contents and saves the current workspace to a recovery backup alongside the database before switching. **Samples/Working-memory.mindboard** restores the demonstration workspace. To inspect a backup separately, start Mastermind with an empty workspace directory and restore it there.

```powershell
.\Mastermind.exe --workspace "$env:LOCALAPPDATA\Mastermind-Review"
```

## Keyboard shortcuts

| Keys | Action |
| --- | --- |
| Ctrl+O / Ctrl+F / Ctrl+S | Import / search / save now |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Ctrl+C / Ctrl+X / Ctrl+V / Ctrl+D | Copy / cut / paste board objects or a copied image / duplicate |
| Ctrl+A / Delete | Select visible cards / delete selection |
| V / H / C / L / P / N / Ctrl+G | Select / hand / string / lasso / pin / sticky note / group |
| Mouse wheel / + / − / F | Zoom around the pointer / zoom in / zoom out / fit board |
| Space+drag / middle-drag / arrow keys | Pan |
| Page Up / Page Down on canvas | Select previous / next object |
| Enter / Escape | Open selection / cancel gesture or isolation |
| Alt+Left / Alt+Right / Alt+Up | Back / forward / parent board |
| F6 | Move focus between the workspace tree and board or outline |

## Build from source

Open the project root or the ZIP's **Source** folder in VS Code or Visual Studio. Use Windows 10 build 19041 or newer on x64 with a .NET 10 SDK and access to the project's NuGet dependencies, including the Windows SDK targeting pack. Prebuilt sample files and the PDF renderer are included.

```powershell
dotnet build Mastermind.slnx -c Release
dotnet run --project src/Mastermind.App -c Release
.\tools\verify.ps1
.\tools\package.ps1
```

The packaging script writes a ZIP under `artifacts/release`. Use `-SelfContained` to include the runtime. Both scripts accept `-PackageSources` for an offline NuGet feed. **ARCHITECTURE.md** describes the layers and persistence model. **TESTING.md** lists the acceptance checks and the separate desktop Office test.

## Publish a Windows update

Run these commands in PowerShell from the Mastermind project. To build and try an installer locally, run the first command. Open the resulting `artifacts\installer\0.1.0\Mastermind-Setup.exe`.

```powershell
.\tools\build-installer.ps1 -Version 0.1.0
```

Sign in to GitHub CLI as **slatz07** and publish the tested build to [slatz07/Mastermind](https://github.com/slatz07/Mastermind/releases). The script uploads the installer, the full update package and its feed to a draft, verifies their hashes on GitHub and publishes it. You can rerun the command after an interrupted upload.

```powershell
.\tools\publish-release.ps1 -Version 0.1.0 -Notes "First public Windows installer."
```

For the next release, use a higher version and describe your changes. The publish command builds the new version when its local installer is missing. For a local test first, run the build command with that same version. The public download link above always serves the latest published installer.

```powershell
.\tools\publish-release.ps1 -Version 0.1.1 -Notes "Describe what changed."
```
