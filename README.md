# PopUpBook Studio

PopUpBook Studio is a Windows-first desktop CAD application for designing, folding, simulating, and manufacturing pop-up book mechanisms.

The repository is in initial development. The detailed product and architecture specification is in [ReadMe.md](ReadMe.md).

## Developer quick start

### Prerequisites

- .NET SDK 11 or later
- Windows 11 for WPF and WebView2 development
- Node.js 24 or later for the React editor
- Git

The geometry, kinematics, and project libraries can be built on Linux or macOS. The WPF desktop shell is Windows-only.

### Build and test

```bash
dotnet restore PopUpBookStudio.slnx
dotnet build PopUpBookStudio.slnx
dotnet test PopUpBookStudio.slnx
```

## Repository layout

```text
src/
  PopUpBookStudio.Geometry/   2D/3D geometry types and operations
  PopUpBookStudio.Kinematics/ Mechanism graphs and fold transforms
  PopUpBookStudio.Project/    Project model and persistence
tests/
  PopUpBookStudio.Geometry.Tests/
ReadMe.md                     Full product specification
CONTRIBUTING.md               Development and contribution guidelines
```

## Architecture rules

- Keep geometry and kinematics independent of WPF and React.
- Keep the internal geometry unit in millimeters.
- Use JSON for project serialization.
- Prefer small, deterministic, unit-tested changes.
- Do not add UI or rendering dependencies to geometry or kinematics libraries.

## Current scope

The initial MVP is the WPF desktop shell, React editor, single-hinge and V-fold mechanisms, 3D simulation, project save/load, and SVG cut-and-crease export. Closed-loop solving and automatic mechanism synthesis are intentionally deferred.