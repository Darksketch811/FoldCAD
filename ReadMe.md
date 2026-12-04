# PopUpBook Studio
### Professional 2D/3D Pop-Up Book Design & Paper Engineering Software

**Project Type:** Desktop CAD Application  
**Platform:** Windows (initial release)  
**Architecture:** WPF + WebView2 + React + Three.js + C#  
**Status:** In development — foundation, geometry, and basic 2D editor started; Windows desktop testing pending
**License:** MIT (see [LICENSE](LICENSE))

---

## 1. Project Overview

PopUpBook Studio is a professional desktop application for designing, simulating, and manufacturing paper-engineered pop-up books.

The application enables users to create custom paper structures using geometric panels, fold lines, hinges, and reusable mechanical components.

Unlike template-based pop-up book makers, PopUpBook Studio aims to provide a flexible mechanism design environment where users can construct, combine, animate, validate, and export complex pop-up structures.

The application combines:

- A precision 2D paper design editor
- A 3D folding and animation viewport
- A reusable pop-up mechanism library
- A custom geometry calculation engine
- A deterministic kinematic solver
- Constraint validation and collision detection
- Printable cut-and-crease pattern generation
- SVG, PDF, and DXF export capabilities

The primary objective is to create a desktop paper-engineering CAD system that supports both predefined mechanisms and user-defined structures.

---

## 2. Project Goals

### Primary Goals

1. Design pop-up book mechanisms without being restricted to a small number of templates.
2. Create custom paper panels and fold lines.
3. Simulate the opening and closing of connected paper structures.
4. Maintain geometric relationships between connected panels.
5. Support multiple mechanisms within a single book spread.
6. Generate accurate 2D manufacturing patterns.
7. Export print-ready files with separate cut and crease layers.
8. Provide a professional desktop interface suitable for engineering workflows.

### Secondary Goals

- Support reusable mechanism components.
- Allow users to save custom mechanisms.
- Provide assembly instructions.
- Support paper thickness and manufacturing tolerances.
- Provide undo/redo and project versioning.
- Support future macOS and Linux versions.

---

## 3. Application Scope

### Included

- 2D page and panel drawing
- 3D paper panel visualization
- Hinge and fold definition
- Mechanism construction
- Forward kinematics
- Constraint validation
- Fold-angle animation
- Collision detection
- Flat pattern generation
- SVG/PDF/DXF export
- Project save/load
- Mechanism library

### Future Features

- Advanced closed-loop constraint solving
- Automatic mechanism synthesis
- Paper deformation simulation
- Material stress estimation
- Multi-user collaboration
- Cloud project storage
- AI-assisted mechanism suggestions
- Automated assembly instruction generation

---

## 4. Technology Stack

### Desktop Application

| Technology | Purpose |
|---|---|
| C# | Core application and geometry logic |
| .NET | Runtime and application framework |
| WPF | Desktop interface |
| WebView2 | Embedded web-based editor |
| MVVM | Desktop UI architecture |

### Frontend Editor

| Technology | Purpose |
|---|---|
| React | UI components |
| TypeScript | Frontend development |
| Three.js | 3D rendering |
| React Three Fiber | Optional React integration for Three.js |
| SVG / Konva.js | 2D drawing editor |
| Zustand or Redux Toolkit | Editor state management |

### Geometry and Solver

| Technology | Purpose |
|---|---|
| Custom double-precision types | Internal point, vector, matrix, and quaternion operations |
| System.Numerics | Interop with platform APIs where needed |
| Custom C# geometry library | Panel and hinge calculations |
| Quaternion mathematics | 3D rotations |
| Custom kinematic solver | Mechanism transformations |
| Numerical optimization | Advanced constraint solving |

### Export

| Format | Purpose |
|---|---|
| SVG | Vector cut and crease patterns |
| PDF | Printable manufacturing templates |
| DXF | CAD and laser-cutting workflows |
| JSON | Project storage |

### Storage

Initial release:

- Local JSON project files
- Local asset folders
- Optional SQLite for mechanism library and metadata

---

## 5. System Architecture

The application will use a modular architecture.

```text
PopUpBookStudio
│
├── PopUpBookStudio.Desktop
│   ├── WPF Application
│   ├── Main Window
│   ├── Toolbar
│   ├── Dockable Panels
│   ├── Project Management
│   └── WebView2 Host
│
├── PopUpBookStudio.Editor
│   ├── React Application
│   ├── 2D Editor
│   ├── 3D Viewport
│   ├── Mechanism Editor
│   ├── Timeline
│   └── Properties Panel
│
├── PopUpBookStudio.Geometry
│   ├── Vector Operations
│   ├── Matrix Operations
│   ├── Quaternion Operations
│   ├── Polygon Geometry
│   ├── Panel Geometry
│   └── Hinge Geometry
│
├── PopUpBookStudio.Kinematics
│   ├── Mechanism Graph
│   ├── Forward Kinematics
│   ├── Constraint Definitions
│   ├── Constraint Solver
│   └── Collision Validation
│
├── PopUpBookStudio.Mechanisms
│   ├── VFold
│   ├── ParallelFold
│   ├── BoxFold
│   ├── Platform
│   ├── PullTab
│   └── CustomMechanism
│
├── PopUpBookStudio.Export
│   ├── SVG Exporter
│   ├── PDF Exporter
│   ├── DXF Exporter
│   └── Assembly Instructions
│
├── PopUpBookStudio.Project
│   ├── Project Model
│   ├── JSON Serialization
│   ├── Asset Management
│   └── Version Migration
│
└── PopUpBookStudio.Tests
    ├── Geometry Tests
    ├── Kinematics Tests
    ├── Constraint Tests
    └── Export Tests
```

---

## 6. Desktop User Interface

The application should follow a CAD-style workspace.

### Main Workspace

```text
┌─────────────────────────────────────────────────────────────┐
│ File  Edit  View  Mechanisms  Simulation  Export  Help     │
├─────────────────────────────────────────────────────────────┤
│ Toolbar: Select | Panel | Cut | Crease | Hinge | Fold      │
├───────────────┬─────────────────────────┬───────────────────┤
│               │                         │                   │
│ Mechanism     │                         │ Properties        │
│ Library       │       2D Editor         │                   │
│               │                         │ Panel Settings    │
│ V-Fold        │                         │ Hinge Settings    │
│ Parallel      │                         │ Fold Angle        │
│ Box Fold      │                         │ Material          │
│ Platform      │                         │                   │
│               │                         │                   │
├───────────────┴─────────────────────────┴───────────────────┤
│ Timeline: Closed ─────────────── Open                     │
├─────────────────────────────────────────────────────────────┤
│ Status: Ready | Units: mm | Zoom: 100% | Constraints: OK    │
└─────────────────────────────────────────────────────────────┘
```

### Main UI Components

- Main menu
- Toolbar
- Mechanism library
- 2D paper editor
- 3D viewport
- Properties panel
- Layer manager
- Animation timeline
- Constraint diagnostics
- Export panel

### User Interaction

The application should support:

- Mouse selection
- Dragging panels and vertices
- Snapping to grid
- Snapping to edges
- Dimension input
- Keyboard shortcuts
- Multi-selection
- Undo and redo
- Context menus

---

## 7. Geometry Engine

The geometry engine is responsible for all mathematical calculations related to paper structures.

It must remain independent of the UI and rendering engine.

### 7.1 Coordinate System

Use a consistent coordinate system.

Recommended:

- X: Horizontal page direction
- Y: Vertical page direction
- Z: Depth direction

All internal geometry calculations should use a consistent unit system.

Recommended internal unit: millimeters.

Three.js can use the same numerical units for rendering.

### 7.2 Core Geometry Types

```csharp
public class Point2D
{
    public double X { get; set; }
    public double Y { get; set; }
}

public class Point3D
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
}

public class Panel
{
    public string Id { get; set; }

    public List<Point3D> Vertices { get; set; }

    public string ParentPanelId { get; set; }

    public List<string> HingeIds { get; set; }
}
```

### 7.3 Required Mathematical Operations

The geometry library must support:

- Vector addition and subtraction
- Vector magnitude
- Vector normalization
- Dot product
- Cross product
- Point-to-line distance
- Line intersection
- Polygon area
- Polygon containment
- Surface normal calculation
- Matrix transformations
- Quaternion rotation
- Coordinate conversion

### 7.4 Rotation Around an Arbitrary Axis

A paper panel must rotate around its hinge axis.

The transformation is:

```text
P' = H + R(P - H)
```

Where:

- P = original point
- H = hinge point
- R = rotation matrix or quaternion
- P' = transformed point

The engine must support arbitrary hinge orientations.

### 7.5 Geometry Validation

Validate:

- Degenerate panels
- Zero-length edges
- Invalid polygons
- Self-intersecting polygons
- Duplicate vertices
- Invalid hinge connections
- Incorrect panel dimensions

---

## 8. Paper Panel Model

A panel represents a rigid piece of paper.

Each panel should contain:

- Unique identifier
- Polygon geometry
- Local coordinate system
- Parent panel
- Child panels
- Hinge connections
- Material properties
- Artwork references
- Manufacturing metadata

### Panel Types

- Rectangular panel
- Triangular panel
- Custom polygon panel
- Curved panel (future)
- Composite panel

### Panel Transformation

Each panel should have:

- Local position
- Local rotation
- World position
- World rotation
- Transformation matrix

The transformation hierarchy should be calculated through the mechanism graph.

---

## 9. Hinge and Fold Model

A hinge connects two paper panels.

### Hinge Properties

```csharp
public class Hinge
{
    public string Id { get; set; }

    public string PanelAId { get; set; }

    public string PanelBId { get; set; }

    public Point3D StartPoint { get; set; }

    public Point3D EndPoint { get; set; }

    public double FoldAngle { get; set; }

    public FoldType FoldType { get; set; }
}
```

### Fold Types

```csharp
public enum FoldType
{
    Mountain,
    Valley,
    Neutral
}
```

### Hinge Requirements

- Arbitrary hinge direction
- Adjustable fold angle
- Mountain and valley orientation
- Shared hinge geometry
- Angle limits
- Parent-child relationships
- Fold animation

The hinge model must distinguish the geometric hinge axis from the manufacturing crease line.

---

## 10. Mechanism Library

The application should provide reusable mechanism components.

### Initial Mechanisms

#### V-Fold

Two panels connected to a shared hinge.

Features:

- Symmetric V-fold
- Asymmetric V-fold
- Adjustable opening angle
- Adjustable panel dimensions

#### Parallel Fold

Multiple connected panels designed to maintain parallel relationships.

Features:

- Multiple hinge connections
- Adjustable panel height
- Adjustable opening angle
- Linked fold movement

#### Box Fold

A box-shaped structure using connected panels.

Features:

- Box walls
- Base panel
- Lid or top panel
- Adjustable dimensions

#### Floating Platform

A panel elevated above the book base.

Features:

- Multiple support hinges
- Platform height
- Adjustable support angle
- Platform orientation

#### Pull Tab

A sliding paper component that drives another panel.

Features:

- Linear movement
- Sliding constraint
- Connected hinge movement
- Adjustable travel distance

### Mechanism Interface

```csharp
public interface IMechanism
{
    string Id { get; }

    string Name { get; }

    List<Panel> Panels { get; }

    List<Hinge> Hinges { get; }

    void Initialize();

    void Update(double parameter);

    ValidationResult Validate();
}
```

Every mechanism should be reusable, resizable, and configurable.

---

## 11. Kinematic Solver

The kinematic solver calculates the positions and orientations of connected panels.

### 11.1 Forward Kinematics

Forward kinematics calculates panel transformations from known fold parameters.

Example:

```text
Book Page
   │
 Hinge 1
   │
 Panel A
   │
 Hinge 2
   │
 Panel B
```

When the hinge angles are known, the solver calculates the world transformation of each panel.

### 11.2 Transformation Hierarchy

Use a parent-child mechanism graph.

```text
Root Panel
   │
   ├── Hinge 1
   │      │
   │    Panel A
   │      │
   │    Hinge 2
   │      │
   │    Panel B
   │
   └── Hinge 3
          │
        Panel C
```

Each panel inherits the transformation of its parent.

### 11.3 Constraint Types

Initial constraint types:

- Fixed constraint
- Revolute hinge constraint
- Fold-angle constraint
- Distance constraint
- Parallel constraint

Future constraint types:

- Sliding constraint
- Gear-like relationship
- Closed-loop constraint
- Collision constraint
- Surface contact constraint

### 11.4 Constraint Equation

A hinge constraint requires the connected panels to share the same hinge geometry.

```text
HingePointA = HingePointB
```

The solver should calculate the difference between the connected hinge points.

```text
ConstraintError = HingePointA - HingePointB
```

The constraint is satisfied when the error is within a specified tolerance.

### 11.5 Solver Strategy

Initial implementation:

1. Build the mechanism graph.
2. Identify the root panel.
3. Traverse connected panels.
4. Calculate transformations using forward kinematics.
5. Validate hinge connections.
6. Validate fold-angle limits.
7. Detect collisions.
8. Return panel transformations.

For tree-shaped mechanisms, use deterministic forward kinematics.

For closed-loop mechanisms, implement a numerical constraint solver in a later phase.

### 11.6 Numerical Solver

Future solver options:

- Newton-Raphson
- Levenberg-Marquardt
- Gauss-Newton
- Position-based constraint correction

The solver should minimize constraint error while respecting fixed panels and fold-angle limits.

---

## 12. 3D Rendering Engine

Three.js will provide the interactive 3D visualization.

### Rendering Features

- Paper panel meshes
- Surface materials
- Front and back faces
- Panel selection
- Hinge visualization
- Fold animation
- Camera orbit
- Camera zoom
- Camera pan
- Grid and axes
- Lighting and shadows

### 3D Scene Structure

```text
Scene
│
├── Camera
├── Lights
├── Grid
│
├── BookRoot
│   │
│   ├── RootPanel
│   │
│   ├── PanelA
│   │
│   ├── PanelB
│   │
│   └── PanelC
│
└── Helpers
    ├── HingeAxes
    ├── PanelNormals
    └── SelectionOutline
```

### Rendering Requirements

The renderer must support:

- Dynamic panel geometry
- Transformation updates
- Efficient scene updates
- Accurate panel orientation
- Interactive picking
- Smooth animation

The rendering engine must not be responsible for solving geometric constraints.

It should receive calculated transformations from the geometry and kinematics modules.

---

## 13. 2D Editor

The 2D editor is the primary design workspace.

### Drawing Tools

- Select tool
- Move tool
- Panel drawing tool
- Polygon tool
- Cut-line tool
- Crease-line tool
- Hinge tool
- Dimension tool
- Artwork placement tool

### Editor Features

- Grid snapping
- Vertex snapping
- Edge snapping
- Dimension input
- Zoom and pan
- Layer management
- Multi-selection
- Grouping
- Copy and paste
- Undo and redo

### Manufacturing Layers

```text
Layers
│
├── Artwork
├── Panel Boundaries
├── Cut Lines
├── Mountain Creases
├── Valley Creases
├── Glue Tabs
├── Registration Marks
└── Dimensions
```

---

## 14. Animation and Simulation

The application should allow users to animate mechanisms from closed to open.

### Animation Parameters

- Start angle
- End angle
- Opening duration
- Closing duration
- Easing function
- Mechanism dependency
- Timeline keyframes

### Simulation Requirements

- Smooth fold transitions
- Adjustable fold angles
- Pause and resume
- Reverse animation
- Step-by-step movement
- Scrubbing through the timeline

### Simulation Modes

1. Interactive fold mode
2. Full opening animation
3. Full closing animation
4. Mechanism inspection mode

The simulation should be deterministic.

A specified fold parameter must always produce the same geometric configuration.

---

## 15. Collision Detection

Collision detection is necessary to prevent paper panels from passing through one another.

### Initial Collision Detection

Use polygon and triangle intersection tests.

The initial implementation should detect:

- Panel-to-panel intersection
- Panel-to-book-page intersection
- Invalid overlapping geometry
- Excessive penetration

### Future Improvements

- Continuous collision detection
- Collision-free motion planning
- Paper thickness
- Glue-tab interference
- Manufacturing clearance

The first release can use thin-panel geometry with a configurable tolerance.

---

## 16. Manufacturing and Pattern Export

The application must convert the 3D mechanism into a printable 2D pattern.

### Export Formats

#### SVG

Used for vector cutting and crease patterns.

#### PDF

Used for printing and assembly instructions.

#### DXF

Used for CAD and laser-cutting workflows.

### Export Layers

- Cut lines
- Mountain crease lines
- Valley crease lines
- Glue tabs
- Registration marks
- Artwork
- Dimensions

### Export Requirements

- Scale accuracy
- Page size selection
- Multiple page layouts
- Panel nesting
- Print margins
- Line-style configuration
- Color-coded cut and crease lines

### Manufacturing Validation

Before export, validate:

- Panel dimensions
- Fold angles
- Overlapping cut lines
- Missing crease lines
- Invalid glue tabs
- Panel intersections
- Print boundaries

---

## 17. Project File Format

Use JSON for project storage.

### Example Project Structure

```json
{
  "projectVersion": "1.0",
  "projectName": "My Pop-Up Book",
  "units": "mm",
  "page": {
    "width": 200,
    "height": 150
  },
  "panels": [],
  "cutLines": [],
  "creaseLines": [],
  "hinges": [],
  "mechanisms": [],
  "constraints": [],
  "artwork": [],
  "materials": {}
}
```

### Project Requirements

- Save project
- Open project
- Save as
- Autosave
- Project versioning
- Asset management
- Version migration
- Recovery after unexpected closure

The project file should store design data, not rendered mesh data.

Meshes should be regenerated from the geometry definitions.

---

## 18. WebView2 Communication

The WPF application and the React editor must communicate through a structured message protocol.

### Desktop to Editor

Examples:

- Load project
- Update panel
- Update hinge angle
- Update mechanism
- Request export

### Editor to Desktop

Examples:

- Selection changed
- Project modified
- Save requested
- Export requested
- Constraint validation requested

### Message Format

```json
{
  "type": "UPDATE_FOLD_ANGLE",
  "payload": {
    "hingeId": "hinge-001",
    "angle": 45
  }
}
```

Use versioned message contracts and validate all incoming messages.

The desktop application should own file access and project persistence.

---

## 19. Development Roadmap

### Current priorities

1. **Validate and improve the existing 2D editor in a browser.** Test panel drawing, snapping, selection, editing, and cut/crease lines; fix issues and add focused tests.
2. **Harden the foundation and geometry.** Expand validation and tests, and verify project persistence, autosave, recovery, and migration requirements.
3. **Build the 3D viewport (Phase 4).** Render panels, add camera controls and selection, then support hinge visualization and transformation updates.
4. **Implement folding and mechanisms (Phases 5–6).** Build on the tree-based mechanism graph and deterministic forward kinematics; add fold controls and animation, then V-fold and parallel-fold mechanisms.
5. **Add manufacturing export (Phase 7)** and pursue advanced features (Phase 8) after the MVP is validated.

Windows desktop, WebView2, and autosave/recovery runtime testing is pending until a Windows environment is available. The editor can be developed and previewed in a browser on Linux or macOS, but its desktop-owned project save/load is not available in that preview. The Windows-first desktop architecture remains unchanged.

### Phase 1 — Project Foundation

Duration: 2–3 weeks

- Create solution structure
- Configure WPF application
- Integrate WebView2
- Set up React and TypeScript
- Create project file model
- Implement save/load

Deliverable: Working desktop shell.

### Phase 2 — Geometry Engine

Duration: 3–5 weeks

- Implement vector operations
- Implement matrix transformations
- Implement quaternion rotations
- Implement polygon geometry
- Implement panel model
- Implement hinge model
- Add unit tests

Deliverable: Geometry library.

### Phase 3 — 2D Editor

Duration: 4–6 weeks

- Implement canvas
- Implement panel drawing
- Implement cut and crease lines
- Implement snapping
- Implement selection and editing
- Implement properties panel

Deliverable: Functional 2D paper editor.

### Phase 4 — 3D Rendering

Duration: 3–5 weeks

- Create Three.js scene
- Generate panel meshes
- Implement camera controls
- Implement panel selection
- Implement hinge visualization
- Implement transformation updates

Deliverable: Interactive 3D viewport.

### Phase 5 — Kinematic Engine

Duration: 5–8 weeks

- Implement mechanism graph for tree-shaped mechanisms (implemented)
- Implement deterministic forward kinematics (implemented)
- Implement hinge constraints (single shared-edge preview started)
- Implement fold-angle controls (single-hinge preview started)
- Implement mechanism validation
- Implement animation

Deliverable: Working V-fold and parallel-fold simulation.

### Phase 6 — Mechanism Library

Duration: 4–8 weeks

- Implement box folds
- Implement floating platforms
- Implement pull tabs
- Implement reusable mechanism components
- Implement mechanism parameter editing

Deliverable: Initial mechanism library.

### Phase 7 — Manufacturing Export

Duration: 4–6 weeks

- Implement SVG export
- Implement PDF export
- Implement DXF export
- Implement pattern validation
- Implement print layout

Deliverable: Printable pop-up book patterns.

### Phase 8 — Advanced Features

Duration: 8–16 weeks

- Closed-loop constraint solving
- Collision detection
- Paper thickness
- Mechanism combination
- Advanced animation
- Manufacturing optimization

Deliverable: Professional beta version.

These estimates assume one experienced developer working full-time. A production-quality application will require additional testing, refinement, and physical prototyping.

---

## 20. Testing Strategy

### Geometry Tests

Test:

- Vector operations
- Rotation calculations
- Quaternion transformations
- Polygon intersections
- Point-to-line distances
- Coordinate conversions

### Kinematics Tests

Test:

- Single hinge
- Two connected hinges
- Multiple panel chains
- Parallel fold relationships
- Fixed root panel
- Fold-angle limits

### Constraint Tests

Test:

- Hinge alignment
- Fixed constraints
- Invalid mechanism graphs
- Closed-loop mechanisms
- Constraint convergence

### Export Tests

Test:

- SVG dimensions
- PDF scale
- Cut and crease separation
- DXF geometry
- Pattern boundaries

### Physical Validation

Every important mechanism should be tested using a printed paper prototype.

A mathematically correct 3D model does not automatically guarantee a manufacturable paper structure.

---

## 21. Performance Requirements

Initial targets:

- Smooth interactive viewport at 60 FPS for typical projects
- Responsive fold-angle updates
- Fast project loading
- Efficient panel mesh updates
- Incremental constraint recalculation
- Background export for large projects

The solver should recalculate only affected mechanisms when possible.

Avoid rebuilding the entire scene after every parameter change.

---

## 22. Security and Reliability

- Validate project files before loading.
- Prevent unsafe file path access.
- Validate WebView2 messages.
- Keep file access in the desktop process.
- Handle malformed geometry.
- Provide autosave and recovery.
- Use structured logging.
- Avoid executing arbitrary project scripts.

---

## 23. Initial MVP Definition

The first usable release should include:

- Windows desktop application
- WPF shell
- WebView2 editor
- 2D paper panel editor
- 3D rendering viewport
- Custom geometry library
- Single hinge mechanism
- V-fold mechanism
- Parallel-fold mechanism
- Forward kinematics
- Fold-angle slider
- Open/close animation
- Project save/load
- SVG cut-and-crease export

The MVP should not attempt to support arbitrary closed-loop mechanisms or automatic paper-engineering synthesis.

Those features should be introduced after the basic geometry and kinematic engine has been validated.

---

## 24. Definition of Done

The project can be considered ready for its first beta when:

- Users can draw custom panels.
- Users can define arbitrary hinge lines.
- Connected panels fold correctly.
- Mechanisms can be combined into a book spread.
- The 3D simulation matches the geometric model.
- Constraint errors are reported clearly.
- Designs can be saved and reopened.
- Printable patterns can be exported.
- Physical prototypes can be assembled successfully.
- The application remains responsive during normal editing.

---

## 25. Final Technical Recommendation

Build PopUpBook Studio as a Windows-first desktop CAD application using:

**WPF + WebView2 + React + Three.js + C# Geometry Engine + Custom Kinematic Solver**

Keep the geometry engine and kinematic solver independent from the UI and renderer.

Start with deterministic forward kinematics for tree-shaped mechanisms. Add numerical constraint solving only when the application needs closed-loop mechanisms or more complex interdependent folding structures.

The long-term objective is to create a flexible paper-engineering platform where users can design their own mechanisms rather than selecting from a limited collection of predefined pop-up templates.
