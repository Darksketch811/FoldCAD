import { useCallback, useEffect, useRef, useState } from 'react'
import './App.css'
import ThreeViewport from './ThreeViewport'

type Point = { x: number; y: number }
type PanelData = { id: string; vertices: Point[] }
type EditorLine = { id: string; start: Point; end: Point }
type Tool = 'select' | 'panel' | 'cut' | 'crease'

type Project = {
  projectVersion: string
  projectName: string
  units: string
  page: { width: number; height: number }
  panels: PanelData[]
  cutLines: EditorLine[]
  creaseLines: EditorLine[]
  hinges: Record<string, unknown>[]
  mechanisms: Record<string, unknown>[]
  constraints: Record<string, unknown>[]
  artwork: Record<string, unknown>[]
  materials: Record<string, unknown>
}

type EditorMessage =
  | { version: 1; type: 'PROJECT_UPDATED'; payload: Project }
  | { version: 1; type: 'SAVE_REQUESTED'; payload: Record<string, never> }
  | { version: 1; type: 'EDITOR_READY'; payload: Record<string, never> }

type DesktopMessage =
  | { version: 1; type: 'LOAD_PROJECT'; payload: Project }
  | { version: 1; type: 'PROJECT_SAVED'; payload: { projectName: string } }

type WebViewBridge = {
  postMessage: (message: EditorMessage) => void
  addEventListener: (type: 'message', listener: (event: MessageEvent<DesktopMessage>) => void) => void
  removeEventListener: (type: 'message', listener: (event: MessageEvent<DesktopMessage>) => void) => void
}

type DragState = { panelId: string; start: Point; vertices: Point[] }

declare global {
  interface Window {
    chrome?: { webview?: WebViewBridge }
  }
}

const initialProject: Project = {
  projectVersion: '1.0',
  projectName: 'Untitled Pop-Up Book',
  units: 'mm',
  page: { width: 200, height: 150 },
  panels: [],
  cutLines: [],
  creaseLines: [],
  hinges: [],
  mechanisms: [],
  constraints: [],
  artwork: [],
  materials: {},
}

const gridSize = 5
const snapDistance = 3

function distance(first: Point, second: Point) {
  return Math.hypot(first.x - second.x, first.y - second.y)
}

function snapPoint(point: Point, project: Project, enabled: boolean, excludedPanelId?: string): Point {
  if (!enabled) return point

  let bestPoint: Point | undefined
  let bestDistance = snapDistance
  for (const panel of project.panels) {
    if (panel.id === excludedPanelId) continue
    for (let index = 0; index < panel.vertices.length; index++) {
      const start = panel.vertices[index]
      const end = panel.vertices[(index + 1) % panel.vertices.length]
      const vertexDistance = distance(point, start)
      if (vertexDistance < bestDistance) {
        bestDistance = vertexDistance
        bestPoint = start
      }

      const edgeAmount = Math.max(0, Math.min(1,
        ((point.x - start.x) * (end.x - start.x) + (point.y - start.y) * (end.y - start.y)) /
        ((end.x - start.x) ** 2 + (end.y - start.y) ** 2 || 1)))
      const edgePoint = {
        x: start.x + edgeAmount * (end.x - start.x),
        y: start.y + edgeAmount * (end.y - start.y),
      }
      const edgeDistance = distance(point, edgePoint)
      if (edgeDistance < bestDistance) {
        bestDistance = edgeDistance
        bestPoint = edgePoint
      }
    }
  }

  return bestPoint ?? {
    x: Math.round(point.x / gridSize) * gridSize,
    y: Math.round(point.y / gridSize) * gridSize,
  }
}

function polygonArea(vertices: Point[]) {
  return Math.abs(vertices.reduce((sum, point, index) => {
    const next = vertices[(index + 1) % vertices.length]
    return sum + point.x * next.y - next.x * point.y
  }, 0) / 2)
}

  function segmentsIntersect(a: Point, b: Point, c: Point, d: Point) {
    const cross = (first: Point, second: Point, third: Point) =>
      (second.x - first.x) * (third.y - first.y) - (second.y - first.y) * (third.x - first.x)
    const onSegment = (first: Point, second: Point, point: Point) =>
      Math.abs(cross(first, second, point)) < 1e-8 &&
      point.x >= Math.min(first.x, second.x) - 1e-8 &&
      point.x <= Math.max(first.x, second.x) + 1e-8 &&
      point.y >= Math.min(first.y, second.y) - 1e-8 &&
      point.y <= Math.max(first.y, second.y) + 1e-8

    const firstSide = cross(a, b, c)
    const secondSide = cross(a, b, d)
    const thirdSide = cross(c, d, a)
    const fourthSide = cross(c, d, b)
    return (firstSide * secondSide < 0 && thirdSide * fourthSide < 0) ||
      onSegment(a, b, c) || onSegment(a, b, d) || onSegment(c, d, a) || onSegment(c, d, b)
  }

  function hasSelfIntersections(vertices: Point[]) {
    for (let first = 0; first < vertices.length; first++) {
      const firstNext = (first + 1) % vertices.length
      for (let second = first + 1; second < vertices.length; second++) {
        const secondNext = (second + 1) % vertices.length
        if (firstNext === second || secondNext === first) continue
        if (segmentsIntersect(vertices[first], vertices[firstNext], vertices[second], vertices[secondNext])) return true
      }
    }
    return false
  }

function App() {
  const [project, setProject] = useState(initialProject)
  const [status, setStatus] = useState('All changes saved')
  const [tool, setTool] = useState<Tool>('select')
  const [selectedPanelId, setSelectedPanelId] = useState<string | null>(null)
  const [draftVertices, setDraftVertices] = useState<Point[]>([])
  const [draftLineStart, setDraftLineStart] = useState<Point | null>(null)
  const [dragPreview, setDragPreview] = useState<{ panelId: string; vertices: Point[] } | null>(null)
  const [snapEnabled, setSnapEnabled] = useState(true)
  const [visibleLayers, setVisibleLayers] = useState({ panels: true, cuts: true, creases: true })
  const [viewMode, setViewMode] = useState<'2d' | '3d'>('2d')
  const dragState = useRef<DragState | null>(null)
  const svgRef = useRef<SVGSVGElement>(null)

  const selectedPanel = project.panels.find((panel) => panel.id === selectedPanelId)

  const publishProject = useCallback((updatedProject: Project) => {
    setProject(updatedProject)
    setStatus('Unsaved changes')
    window.chrome?.webview?.postMessage({
      version: 1,
      type: 'PROJECT_UPDATED',
      payload: updatedProject,
    })
  }, [])

  const finishPanel = useCallback(() => {
    if (draftVertices.length < 3 || polygonArea(draftVertices) < 0.01 || hasSelfIntersections(draftVertices)) {
      setStatus('A panel must have at least three points and a valid, non-zero area')
      return
    }

    const panel = { id: crypto.randomUUID(), vertices: draftVertices }
    publishProject({ ...project, panels: [...project.panels, panel] })
    setSelectedPanelId(panel.id)
    setDraftVertices([])
    setTool('select')
  }, [draftVertices, project, publishProject])

  useEffect(() => {
    const bridge = window.chrome?.webview
    if (!bridge) return

    const handleMessage = (event: MessageEvent<DesktopMessage>) => {
      if (event.data.version !== 1) return
      if (event.data.type === 'PROJECT_SAVED') {
        setStatus('All changes saved')
        return
      }

      const loadedProject = event.data.payload
      setProject({
        ...loadedProject,
        panels: loadedProject.panels ?? [],
        cutLines: loadedProject.cutLines ?? [],
        creaseLines: loadedProject.creaseLines ?? [],
      })
      setSelectedPanelId(null)
      setStatus('All changes saved')
    }

    bridge.addEventListener('message', handleMessage)
    bridge.postMessage({ version: 1, type: 'EDITOR_READY', payload: {} })
    return () => bridge.removeEventListener('message', handleMessage)
  }, [])

  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.target instanceof HTMLInputElement) return
      if (event.key === 'Escape') {
        setDraftVertices([])
        setDraftLineStart(null)
        return
      }

      if (event.key === 'Enter' && tool === 'panel' && draftVertices.length >= 3) {
        finishPanel()
        return
      }

      if ((event.key === 'Delete' || event.key === 'Backspace') && selectedPanelId) {
        publishProject({ ...project, panels: project.panels.filter((panel) => panel.id !== selectedPanelId) })
        setSelectedPanelId(null)
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [draftVertices, finishPanel, project, publishProject, selectedPanelId, tool])

  const pointerToPage = (event: React.PointerEvent<SVGSVGElement>): Point => {
    const bounds = event.currentTarget.getBoundingClientRect()
    return {
      x: (event.clientX - bounds.left) / bounds.width * project.page.width,
      y: (event.clientY - bounds.top) / bounds.height * project.page.height,
    }
  }

  const handlePointerDown = (event: React.PointerEvent<SVGSVGElement>) => {
    const point = snapPoint(pointerToPage(event), project, snapEnabled)

    if (tool === 'panel') {
      if (draftVertices.length >= 3 && distance(point, draftVertices[0]) <= snapDistance) {
        finishPanel()
      } else {
        setDraftVertices((vertices) => [...vertices, point])
      }
      return
    }

    if (tool === 'cut' || tool === 'crease') {
      if (!draftLineStart) {
        setDraftLineStart(point)
        return
      }

      if (distance(draftLineStart, point) > 0.01) {
        const line = { id: crypto.randomUUID(), start: draftLineStart, end: point }
        publishProject(tool === 'cut'
          ? { ...project, cutLines: [...project.cutLines, line] }
          : { ...project, creaseLines: [...project.creaseLines, line] })
      }
      setDraftLineStart(null)
      return
    }

    const target = event.target instanceof Element ? event.target.closest('[data-panel-id]') : null
    const panelId = target?.getAttribute('data-panel-id') ?? null
    setSelectedPanelId(panelId)
    if (panelId) {
      const panel = project.panels.find((item) => item.id === panelId)
      if (panel) {
        dragState.current = { panelId, start: point, vertices: panel.vertices }
        event.currentTarget.setPointerCapture(event.pointerId)
      }
    }
  }

  const handlePointerMove = (event: React.PointerEvent<SVGSVGElement>) => {
    const drag = dragState.current
    if (!drag) return

    const point = snapPoint(pointerToPage(event), project, snapEnabled, drag.panelId)
    const offset = { x: point.x - drag.start.x, y: point.y - drag.start.y }
    setDragPreview({
      panelId: drag.panelId,
      vertices: drag.vertices.map((vertex) => ({ x: vertex.x + offset.x, y: vertex.y + offset.y })),
    })
  }

  const handlePointerUp = (event: React.PointerEvent<SVGSVGElement>) => {
    const drag = dragState.current
    if (!drag) return

    const point = snapPoint(pointerToPage(event), project, snapEnabled, drag.panelId)
    const offset = { x: point.x - drag.start.x, y: point.y - drag.start.y }
    if (Math.abs(offset.x) > 0.001 || Math.abs(offset.y) > 0.001) {
      publishProject({
        ...project,
        panels: project.panels.map((panel) => panel.id === drag.panelId
          ? { ...panel, vertices: drag.vertices.map((vertex) => ({ x: vertex.x + offset.x, y: vertex.y + offset.y })) }
          : panel),
      })
    }
    dragState.current = null
    setDragPreview(null)
  }

  const handlePointerCancel = () => {
    dragState.current = null
    setDragPreview(null)
  }

  const updateProjectName = (projectName: string) => {
    publishProject({ ...project, projectName })
  }

  const updatePanelVertex = (index: number, axis: keyof Point, value: string) => {
    if (!selectedPanel) return
    const coordinate = Number(value)
    if (!Number.isFinite(coordinate)) return

    publishProject({
      ...project,
      panels: project.panels.map((panel) => panel.id === selectedPanel.id
        ? {
          ...panel,
          vertices: panel.vertices.map((vertex, vertexIndex) =>
            vertexIndex === index ? { ...vertex, [axis]: coordinate } : vertex),
        }
        : panel),
    })
  }

  const setActiveTool = (nextTool: Tool) => {
    setTool(nextTool)
    setDraftVertices([])
    setDraftLineStart(null)
    dragState.current = null
    setDragPreview(null)
  }

  const saveProject = () => {
    window.chrome?.webview?.postMessage({ version: 1, type: 'SAVE_REQUESTED', payload: {} })
    if (!window.chrome?.webview) setStatus('Save is available in the desktop app')
  }

  const toggleLayer = (layer: keyof typeof visibleLayers) => {
    setVisibleLayers((layers) => ({ ...layers, [layer]: !layers[layer] }))
  }

  const panelsToRender = project.panels.map((panel) =>
    dragPreview?.panelId === panel.id ? { ...panel, vertices: dragPreview.vertices } : panel)

  return (
    <main className="workspace">
      <header className="topbar">
        <div className="brand"><span className="brand-mark">P</span> PopUpBook Studio</div>
        <nav className="tools" aria-label="Editor tools">
          <button className={`tool ${tool === 'select' ? 'active' : ''}`} type="button" onClick={() => setActiveTool('select')}>Select</button>
          <button className={`tool ${tool === 'panel' ? 'active' : ''}`} type="button" onClick={() => setActiveTool('panel')}>Panel</button>
          <button className={`tool ${tool === 'cut' ? 'active' : ''}`} type="button" onClick={() => setActiveTool('cut')}>Cut</button>
          <button className={`tool ${tool === 'crease' ? 'active' : ''}`} type="button" onClick={() => setActiveTool('crease')}>Crease</button>
          <button className="tool" type="button" disabled title="Available in a later phase">Hinge</button>
        </nav>
        <button className="save-button" type="button" onClick={saveProject}>Save project</button>
      </header>

      <div className="workarea">
        <aside className="sidebar mechanisms">
          <div className="section-label">PROJECT</div>
          <div className="project-card">
            <div className="document-icon">DOC</div>
            <div><strong>{project.projectName}</strong><span>Pop-up book</span></div>
          </div>
          <div className="section-label library-label">LAYERS</div>
          <label className="layer-option"><input type="checkbox" checked={visibleLayers.panels} onChange={() => toggleLayer('panels')} /><span className="layer-swatch panel-swatch" />Panel boundaries</label>
          <label className="layer-option"><input type="checkbox" checked={visibleLayers.cuts} onChange={() => toggleLayer('cuts')} /><span className="layer-swatch cut-swatch" />Cut lines</label>
          <label className="layer-option"><input type="checkbox" checked={visibleLayers.creases} onChange={() => toggleLayer('creases')} /><span className="layer-swatch crease-swatch" />Crease lines</label>
          <div className="section-label library-label">SNAPPING</div>
          <label className="layer-option snap-option"><input type="checkbox" checked={snapEnabled} onChange={() => setSnapEnabled((enabled) => !enabled)} />Grid, vertices, and edges</label>
          <div className="section-label library-label">DESIGN</div>
          <div className="design-count">{project.panels.length} panels<br />{project.cutLines.length} cuts · {project.creaseLines.length} creases</div>
        </aside>

        <section className="canvas-area" aria-label="Design canvas">
          <div className="canvas-toolbar">
            <span>{viewMode === '2d' ? '2D EDITOR' : '3D VIEWPORT'} <span className="tool-hint">{viewMode === '3d' ? 'Drag to orbit · Scroll to zoom' : tool === 'panel' ? 'Click points, then press Enter to finish' : tool === 'cut' || tool === 'crease' ? 'Click two points to draw a line' : 'Select and drag panels to move them'}</span></span>
            <span>{project.page.width} x {project.page.height} {project.units}</span>
            <button className="toggle-3d" type="button" onClick={() => setViewMode((prev) => prev === '2d' ? '3d' : '2d')}>{viewMode === '3d' ? 'Switch to 2D' : 'Switch to 3D'}</button>
          </div>
          <div className="canvas">
            <div className="page" style={{ aspectRatio: `${project.page.width} / ${project.page.height}` }}>
              {viewMode === '3d' ? (
                <ThreeViewport
                  width={project.page.width}
                  height={project.page.height}
                  panels={panelsToRender}
                  selectedPanelId={selectedPanelId}
                  onSelectPanel={setSelectedPanelId}
                />
              ) : (
                <svg
                  ref={svgRef}
                  className={`drawing-surface tool-${tool}`}
                  viewBox={`0 0 ${project.page.width} ${project.page.height}`}
                  role="img"
                  aria-label="Pop-up book design page"
                  tabIndex={0}
                  onPointerDown={handlePointerDown}
                  onPointerMove={handlePointerMove}
                  onPointerUp={handlePointerUp}
                  onPointerCancel={handlePointerCancel}
                >
                  <defs>
                    <pattern id="paper-grid" width={gridSize} height={gridSize} patternUnits="userSpaceOnUse">
                      <path d={`M ${gridSize} 0 L 0 0 0 ${gridSize}`} fill="none" stroke="#ddd9d0" strokeWidth="0.12" />
                    </pattern>
                  </defs>
                  <rect width={project.page.width} height={project.page.height} fill="#f7f5ef" />
                  <rect width={project.page.width} height={project.page.height} fill="url(#paper-grid)" />
                  {visibleLayers.panels && panelsToRender.map((panel) => (
                    <polygon
                      key={panel.id}
                      data-panel-id={panel.id}
                      points={panel.vertices.map((vertex) => `${vertex.x},${vertex.y}`).join(' ')}
                      className={`panel-shape ${selectedPanelId === panel.id ? 'selected' : ''}`}
                    />
                  ))}
                  {visibleLayers.cuts && project.cutLines.map((line) => (
                    <line key={line.id} x1={line.start.x} y1={line.start.y} x2={line.end.x} y2={line.end.y} className="cut-line" />
                  ))}
                  {visibleLayers.creases && project.creaseLines.map((line) => (
                    <line key={line.id} x1={line.start.x} y1={line.start.y} x2={line.end.x} y2={line.end.y} className="crease-line" />
                  ))}
                  {draftVertices.length > 0 && (
                    <g className="drawing-preview">
                      <polyline points={draftVertices.map((point) => `${point.x},${point.y}`).join(' ')} />
                      {draftVertices.map((point, index) => <circle key={index} cx={point.x} cy={point.y} r="1.1" />)}
                    </g>
                  )}
                  {draftLineStart && (
                    <circle className="drawing-preview" cx={draftLineStart.x} cy={draftLineStart.y} r="1.4" />
                  )}
                </svg>
              )}
            </div>
          </div>
          <footer className="statusbar"><span className="status-dot" />{status}<span className="status-right">Units: mm <i /> Zoom: 100%</span></footer>
        </section>

        <aside className="sidebar properties">
          <div className="section-label">PROJECT SETTINGS</div>
          <label className="field-label" htmlFor="project-name">Name</label>
          <input id="project-name" value={project.projectName} onChange={(event) => updateProjectName(event.target.value)} />
          {selectedPanel ? (
            <>
              <div className="section-label page-label">SELECTED PANEL</div>
              <div className="selected-id">{selectedPanel.id.slice(0, 8)}</div>
              <div className="vertex-table">
                <div className="vertex-heading"><span>VERTEX</span><span>X (mm)</span><span>Y (mm)</span></div>
                {selectedPanel.vertices.map((vertex, index) => (
                  <div className="vertex-row" key={`${selectedPanel.id}-${index}`}>
                    <span>{index + 1}</span>
                    <input aria-label={`Vertex ${index + 1} X coordinate`} type="number" step="0.1" value={vertex.x} onChange={(event) => updatePanelVertex(index, 'x', event.target.value)} />
                    <input aria-label={`Vertex ${index + 1} Y coordinate`} type="number" step="0.1" value={vertex.y} onChange={(event) => updatePanelVertex(index, 'y', event.target.value)} />
                  </div>
                ))}
              </div>
              <button className="delete-button" type="button" onClick={() => {
                publishProject({ ...project, panels: project.panels.filter((panel) => panel.id !== selectedPanel.id) })
                setSelectedPanelId(null)
              }}>Delete panel</button>
            </>
          ) : (
            <>
              <div className="section-label page-label">PAGE</div>
              <label className="field-label" htmlFor="page-width">Width (mm)</label>
              <input id="page-width" value={project.page.width} readOnly />
              <label className="field-label" htmlFor="page-height">Height (mm)</label>
              <input id="page-height" value={project.page.height} readOnly />
              <div className="properties-hint">Choose Panel to draw a shape. Select a panel to edit its vertices.</div>
            </>
          )}
        </aside>
      </div>
    </main>
  )
}

export default App
