# PopUpBook Studio

PopUpBook Studio is a Windows-first desktop CAD application for designing, folding, simulating, and manufacturing pop-up book mechanisms.

The repository is in initial development. The detailed product and architecture specification is in [ReadMe.md](ReadMe.md).

## Developer quick start

### Prerequisites

- .NET SDK 11 or later
- Windows 11 for WPF and WebView2 development
- Microsoft Edge WebView2 Runtime on the Windows machine
- Node.js 24 or later for the React editor
- Git

The geometry, kinematics, and project libraries can be built on Linux or macOS. The WPF desktop shell is Windows-only.

### Build and test

Build the embedded editor first, then build and test the .NET solution:

```bash
npm --prefix src/PopUpBookStudio.Editor ci
npm --prefix src/PopUpBookStudio.Editor run build
npm --prefix src/PopUpBookStudio.Editor test
npx --prefix src/PopUpBookStudio.Editor playwright install chromium
npm --prefix src/PopUpBookStudio.Editor run test:e2e
dotnet restore PopUpBookStudio.slnx
dotnet build PopUpBookStudio.slnx
dotnet test PopUpBookStudio.slnx
```

On Windows, run the desktop app with:

```bash
dotnet run --project src/PopUpBookStudio.Desktop
```

For a browser preview on Linux or macOS, run:

```bash
npm --prefix src/PopUpBookStudio.Editor ci
npm --prefix src/PopUpBookStudio.Editor run dev
```

Open the URL printed by Vite. Project save/load is only available in the Windows desktop host.

## Repository layout

```text
src/
  PopUpBookStudio.Desktop/   WPF shell and WebView2 host
  PopUpBookStudio.Editor/    React and TypeScript editor
  PopUpBookStudio.Geometry/   2D/3D geometry types and operations
  PopUpBookStudio.Kinematics/ Mechanism graphs and fold transforms
  PopUpBookStudio.Project/    Versioned project model and JSON persistence
tests/
  PopUpBookStudio.Geometry.Tests/
  PopUpBookStudio.Project.Tests/
ReadMe.md                     Full product specification
CONTRIBUTING.md               Development and contribution guidelines
```

The WPF host owns project file access. It and the editor exchange versioned JSON messages over the WebView2 bridge. Project files use the `.pbstudio` extension and store editable design data, not generated meshes.
Missing legacy project fields receive defaults on load; malformed page, materials, or collection fields are rejected rather than discarded.

On Windows, unsaved changes are written to a separate recovery copy every 30 seconds in
`%LOCALAPPDATA%\PopUpBookStudio\Recovery`. After an unexpected closure, the app offers to
restore the copy as an unsaved project; use Save As to keep it. Declined copies remain
available for a later launch. Saving, discarding changes, or closing normally removes the
current session's copy. Changes since the last recovery write may be lost.

## 2D editor controls

- Choose **Panel**, click page points, then press Enter to finish; clicking near the first point also closes the panel.
- Choose **Cut** or **Crease** and click two page points to add a line.
- Choose **Select** to select and drag a panel; edit its vertex coordinates in the properties panel, then press Enter or leave the field to apply. Invalid edits are rejected.
- Grid, vertex, and edge snapping can be toggled in the Layers panel. Escape cancels an in-progress drawing, and Delete removes the selected panel.

## Single-hinge preview

In the Windows desktop app, switch to 3D, choose a fixed panel and a folding panel that share exactly one complete edge, then adjust the fold-angle slider. The preview uses the desktop kinematics solver and does not change or save the project. Arbitrary hinge creation, animation, and browser-preview simulation are not yet available.

## Architecture rules

- Keep geometry and kinematics independent of WPF and React.
- Keep the internal geometry unit in millimeters.
- Use JSON for project serialization.
- Prefer small, deterministic, unit-tested changes.
- Do not add UI or rendering dependencies to geometry or kinematics libraries.

## MVP target

The initial MVP is the WPF desktop shell, React editor, single-hinge and V-fold mechanisms, 3D simulation, project save/load, and SVG cut-and-crease export. Closed-loop solving and automatic mechanism synthesis are intentionally deferred.

## Next priorities

1. Test and improve the existing 2D editor in a browser.
2. Harden geometry and project persistence, including tests and recovery.
3. Build the 3D viewport, then extend the tree-based mechanism graph and deterministic forward kinematics with fold controls, animation, and V-fold/parallel-fold support.
4. Add manufacturing export.

Windows desktop testing remains pending. See [the detailed roadmap](ReadMe.md#19-development-roadmap) for the full priorities and subsequent phases.