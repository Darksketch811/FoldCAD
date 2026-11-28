# PopUpBook Studio editor

The editor is a React and TypeScript application hosted by the Windows WPF shell through WebView2.

## Development

```bash
npm ci
npm run dev
npm run build
npm run lint
```

The production build is written to `../PopUpBookStudio.Desktop/wwwroot` and is copied into the desktop output. Run the build before building or launching the desktop application.

The desktop/editor bridge uses versioned JSON messages. The WPF application owns project file access; the editor sends project updates and save requests rather than accessing files directly.
