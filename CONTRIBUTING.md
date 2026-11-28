# Contributing

## Development principles

- Geometry and kinematics must not depend on UI frameworks.
- Internal measurements use millimeters unless a public API states otherwise.
- Add focused tests for geometry and solver behavior.
- Keep project file changes backward compatible or include migration logic.
- Use the existing solution structure rather than creating standalone scripts or experiments.

## Before submitting a change

```bash
npm --prefix src/PopUpBookStudio.Editor ci
npm --prefix src/PopUpBookStudio.Editor run build
dotnet restore PopUpBookStudio.slnx
dotnet build PopUpBookStudio.slnx
dotnet test PopUpBookStudio.slnx
```

For WPF or WebView2 changes, additionally run and validate the desktop application on Windows 11.
