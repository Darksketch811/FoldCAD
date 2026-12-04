import { useCallback, useEffect, useRef, useState } from 'react'
import './App.css'
import ThreeViewport from './ThreeViewport'
import { sharedEdges, type PanelTransforms } from './foldPreview'
import {
  distance,
  gridSize,
  isValidPanel,
  snapPoint,
  snapDistance,
  type Point,
} from './editorGeometry'

type PanelData = { id: string; vertices: Point[] }
type EditorLine = { id: string; start: Point; end: Point }
type FoldType = 'Mountain' | 'Valley' | 'Neutral'
type HingeData = {
  id: string
  panelAId: string
  panelBId: string
  startPoint: Point
  endPoint: Point
  foldAngleDegrees: number
  foldType: FoldType
  minimumFoldAngleDegrees: number
  maximumFoldAngleDegrees: number
}
type Tool = 'select' | 'panel' | 'cut' | 'crease' | 'hinge'

type Project = {
  projectVersion: string
  projectName: string
  units: string
  page: { width: number; height: number }
  panels: PanelData[]
  cutLines: EditorLine[]
  creaseLines: EditorLine[]
  hinges: HingeData[]
  mechanisms: Record<string, unknown>[]
  constraints: Record<string, unknown>[]
  artwork: Record<string, unknown>[]
  materials: Record<string, unknown>
}

type EditorMessage =
  | { version: 1; type: 'PROJECT_UPDATED'; payload: Project }
  | { version: 1; type: 'SAVE_REQUESTED'; payload: Record<string, never> }
  | { version: 1; type: 'EDITOR_READY'; payload: Record<string, never> }
  | { version: 1; type: 'SOLVE_SINGLE_HINGE'; payload: {
    requestId: number
    parentPanel: PanelData
    childPanel: PanelData
    start: Point
    end: Point
    angleDegrees: number
  } }

type DesktopMessage =
  | { version: 1; type: 'LOAD_PROJECT'; payload: Project; isDirty?: boolean }
  | { version: 1; type: 'KINEMATICS_VALIDATION'; payload: { warnings: string[] } }
  | { version: 1; type: 'PROJECT_SAVED'; payload: { projectName: string } }
  | { version: 1; type: 'SINGLE_HINGE_SOLVED'; payload: { requestId: number; transforms: PanelTransforms } }
  | { version: 1; type: 'SINGLE_HINGE_FAILED'; payload: { requestId: number; error: string } }

type WebViewBridge = {
  postMessage: (message: EditorMessage) => void
  addEventListener: (type: 'message', listener: (event: MessageEvent<DesktopMessage>) => void) => void
  removeEventListener: (type: 'message', listener: (event: MessageEvent<DesktopMessage>) => void) => void
}

type DragState = { panelId: string; start: Point; vertices: Point[] }
const noTransforms: PanelTransforms = {}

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

const geometryTolerance = 1e-6

function CoordinateInput({ label, value, onCommit }: {
  label: string
  value: number
  onCommit: (value: string) => boolean
}) {
  const [draft, setDraft] = useState(String(value))

  return (
    <input
      aria-label={label}
      type="number"
      step="0.1"
      value={draft}
      onChange={(event) => setDraft(event.target.value)}
      onBlur={() => {
        if (!onCommit(draft)) setDraft(String(value))
      }}
      onKeyDown={(event) => {
        if (event.key === 'Enter') event.currentTarget.blur()
      }}
    />
  )
}

function dot(first: Point, second: Point) {
  return first.x * second.x + first.y * second.y
}

function cross(first: Point, second: Point) {
  return first.x * second.y - first.y * second.x
}

function edgesFor(vertices: Point[]) {
  return vertices.map((start, index) => ({ start, end: vertices[(index + 1) % vertices.length] }))
}

function resolveFoldType(value: unknown): FoldType {
  return value === 'Mountain' || value === 'Valley' || value === 'Neutral' ? value : 'Neutral'
}

function resolveSharedEdge(firstPanel: PanelData, secondPanel: PanelData) {
  const firstEdges = edgesFor(firstPanel.vertices)
  const secondEdges = edgesFor(secondPanel.vertices)
  let best: { start: Point; end: Point; length: number } | null = null

  for (const firstEdge of firstEdges) {
    const firstVector = { x: firstEdge.end.x - firstEdge.start.x, y: firstEdge.end.y - firstEdge.start.y }
    const firstLength = distance(firstEdge.start, firstEdge.end)
    if (firstLength <= geometryTolerance) continue

    const firstDirection = { x: firstVector.x / firstLength, y: firstVector.y / firstLength }
    for (const secondEdge of secondEdges) {
      const startOffset = { x: secondEdge.start.x - firstEdge.start.x, y: secondEdge.start.y - firstEdge.start.y }
      const endOffset = { x: secondEdge.end.x - firstEdge.start.x, y: secondEdge.end.y - firstEdge.start.y }
      if (Math.abs(cross(firstVector, startOffset)) > geometryTolerance ||
        Math.abs(cross(firstVector, endOffset)) > geometryTolerance) {
        continue
      }

      const secondStart = dot(startOffset, firstDirection)
      const secondEnd = dot(endOffset, firstDirection)
      const overlapStart = Math.max(0, Math.min(secondStart, secondEnd))
      const overlapEnd = Math.min(firstLength, Math.max(secondStart, secondEnd))
      const overlapLength = overlapEnd - overlapStart
      if (overlapLength <= geometryTolerance) continue

      const start = {
        x: firstEdge.start.x + firstDirection.x * overlapStart,
        y: firstEdge.start.y + firstDirection.y * overlapStart,
      }
      const end = {
        x: firstEdge.start.x + firstDirection.x * overlapEnd,
        y: firstEdge.start.y + firstDirection.y * overlapEnd,
      }

      if (!best || overlapLength > best.length) {
        best = { start, end, length: overlapLength }
      }
    }
  }

  return best
}

function App() {
  const [project, setProject] = useState(initialProject)
  const [status, setStatus] = useState('All changes saved')
  const [kinematicWarnings, setKinematicWarnings] = useState<string[]>([])
  const [tool, setTool] = useState<Tool>('select')
  const [selectedPanelId, setSelectedPanelId] = useState<string | null>(null)
  const [selectedHingeId, setSelectedHingeId] = useState<string | null>(null)
  const [draftVertices, setDraftVertices] = useState<Point[]>([])
  const [draftLineStart, setDraftLineStart] = useState<Point | null>(null)
  const [draftHingeStartPanelId, setDraftHingeStartPanelId] = useState<string | null>(null)
  const [dragPreview, setDragPreview] = useState<{ panelId: string; vertices: Point[] } | null>(null)
  const [snapEnabled, setSnapEnabled] = useState(true)
  const [visibleLayers, setVisibleLayers] = useState({ panels: true, hinges: true, cuts: true, creases: true })
  const [viewMode, setViewMode] = useState<'2d' | '3d'>('2d')
  const [parentPanelId, setParentPanelId] = useState('')
  const [childPanelId, setChildPanelId] = useState('')
  const [foldAngle, setFoldAngle] = useState(0)
  const [preview, setPreview] = useState<{ key: string; transforms: PanelTransforms } | null>(null)
  const [previewError, setPreviewError] = useState<{ key: string; error: string } | null>(null)
  const requestSequence = useRef(0)
  const activeRequest = useRef<{ id: number; key: string; panelIds: string[] } | null>(null)
  const dragState = useRef<DragState | null>(null)
  const svgRef = useRef<SVGSVGElement>(null)

  const selectedPanel = project.panels.find((panel) => panel.id === selectedPanelId)
  const selectedHinge = project.hinges.find((hinge) => hinge.id === selectedHingeId) ?? null
  const parentPanel = project.panels.find((panel) => panel.id === parentPanelId)
  const childPanel = project.panels.find((panel) => panel.id === childPanelId)
  const commonEdges = parentPanel && childPanel && parentPanel.id !== childPanel.id
    ? sharedEdges(parentPanel, childPanel)
    : []
  const foldKey = JSON.stringify({ parentPanel, childPanel, foldAngle })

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
    if (!isValidPanel(draftVertices)) {
      setStatus('A panel must have at least three points and a valid, non-zero area')
      return
    }

    const panel = { id: crypto.randomUUID(), vertices: draftVertices }
    publishProject({ ...project, panels: [...project.panels, panel] })
    setSelectedPanelId(panel.id)
    setSelectedHingeId(null)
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

      if (event.data.type === 'KINEMATICS_VALIDATION') {
        setKinematicWarnings(event.data.payload.warnings ?? [])
        return
      }

      if (event.data.type === 'SINGLE_HINGE_SOLVED' || event.data.type === 'SINGLE_HINGE_FAILED') {
        const request = activeRequest.current
        if (!request || event.data.payload?.requestId !== request.id) return
        if (event.data.type === 'SINGLE_HINGE_FAILED') {
          setPreview(null)
          setPreviewError({ key: request.key, error: event.data.payload.error || 'The fold preview failed.' })
          return
        }
        const transforms = event.data.payload.transforms
        if (!transforms || !request.panelIds.every((id) =>
          Array.isArray(transforms[id]) && transforms[id].length === 16 && transforms[id].every(Number.isFinite))) {
          setPreview(null)
          setPreviewError({ key: request.key, error: 'The desktop returned invalid panel transforms.' })
          return
        }
        setPreview({ key: request.key, transforms })
        setPreviewError(null)
        return
      }

      const loadedProject = event.data.payload
      setProject({
        ...loadedProject,
        panels: loadedProject.panels ?? [],
        cutLines: loadedProject.cutLines ?? [],
        creaseLines: loadedProject.creaseLines ?? [],
        hinges: (loadedProject.hinges ?? []).map((hinge) => ({ ...hinge, foldType: resolveFoldType(hinge.foldType) })),
      })
      setSelectedPanelId(null)
      setSelectedHingeId(null)
      setKinematicWarnings([])
      setParentPanelId('')
      setChildPanelId('')
      setFoldAngle(0)
      setStatus(event.data.isDirty ? 'Unsaved changes' : 'All changes saved')
    }

    bridge.addEventListener('message', handleMessage)
    bridge.postMessage({ version: 1, type: 'EDITOR_READY', payload: {} })
    return () => bridge.removeEventListener('message', handleMessage)
  }, [])

  useEffect(() => {
    const bridge = window.chrome?.webview
    activeRequest.current = null
    if (viewMode !== '3d' || !bridge || !parentPanel || !childPanel || commonEdges.length !== 1) return

    const requestId = ++requestSequence.current
    activeRequest.current = { id: requestId, key: foldKey, panelIds: [parentPanel.id, childPanel.id] }
    bridge.postMessage({
      version: 1,
      type: 'SOLVE_SINGLE_HINGE',
      payload: {
        requestId,
        parentPanel,
        childPanel,
        start: commonEdges[0].start,
        end: commonEdges[0].end,
        angleDegrees: foldAngle,
      },
    })
    return () => { activeRequest.current = null }
    // foldKey contains the panel geometry and angle used by this request.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [foldKey, viewMode])

  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.target instanceof HTMLInputElement || event.target instanceof HTMLSelectElement) return
      if (event.key === 'Escape') {
        setDraftVertices([])
        setDraftLineStart(null)
        setDraftHingeStartPanelId(null)
        return
      }

      if (event.key === 'Enter' && tool === 'panel' && draftVertices.length >= 3) {
        finishPanel()
        return
      }

      if ((event.key === 'Delete' || event.key === 'Backspace') && selectedPanelId) {
        publishProject({
          ...project,
          panels: project.panels.filter((panel) => panel.id !== selectedPanelId),
          hinges: project.hinges.filter((hinge) => hinge.panelAId !== selectedPanelId && hinge.panelBId !== selectedPanelId),
        })
        setSelectedPanelId(null)
        setSelectedHingeId(null)
        return
      }

      if ((event.key === 'Delete' || event.key === 'Backspace') && selectedHingeId) {
        publishProject({ ...project, hinges: project.hinges.filter((hinge) => hinge.id !== selectedHingeId) })
        setSelectedHingeId(null)
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [draftVertices, finishPanel, project, publishProject, selectedHingeId, selectedPanelId, tool])

  const pointerToPage = (event: React.PointerEvent<SVGSVGElement>): Point => {
    const bounds = event.currentTarget.getBoundingClientRect()
    return {
      x: (event.clientX - bounds.left) / bounds.width * project.page.width,
      y: (event.clientY - bounds.top) / bounds.height * project.page.height,
    }
  }

  const createHingeBetweenPanels = (firstPanelId: string, secondPanelId: string) => {
    const firstPanel = project.panels.find((panel) => panel.id === firstPanelId)
    const secondPanel = project.panels.find((panel) => panel.id === secondPanelId)
    if (!firstPanel || !secondPanel) {
      setStatus('Choose two valid panels to create a hinge')
      return
    }

    const shared = resolveSharedEdge(firstPanel, secondPanel)
    if (!shared) {
      setStatus('Panels must share a boundary segment to create a hinge')
      return
    }

    const hinge: HingeData = {
      id: crypto.randomUUID(),
      panelAId: firstPanelId,
      panelBId: secondPanelId,
      startPoint: shared.start,
      endPoint: shared.end,
      foldAngleDegrees: 0,
      foldType: 'Neutral',
      minimumFoldAngleDegrees: -180,
      maximumFoldAngleDegrees: 180,
    }

    publishProject({ ...project, hinges: [...project.hinges, hinge] })
    setSelectedPanelId(null)
    setSelectedHingeId(hinge.id)
    setStatus('Hinge created from shared edge')
    setTool('select')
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

    if (tool === 'hinge') {
      const panelTarget = event.target instanceof Element ? event.target.closest('[data-panel-id]') : null
      const panelId = panelTarget?.getAttribute('data-panel-id')
      if (!panelId) {
        setStatus('Click a panel to start hinge creation')
        return
      }

      if (!draftHingeStartPanelId) {
        setDraftHingeStartPanelId(panelId)
        setSelectedPanelId(panelId)
        setSelectedHingeId(null)
        setStatus('Now click the second panel that shares an edge')
        return
      }

      if (draftHingeStartPanelId === panelId) {
        setStatus('Select a different panel for the second hinge side')
        return
      }

      createHingeBetweenPanels(draftHingeStartPanelId, panelId)
      setDraftHingeStartPanelId(null)
      return
    }

    const hingeTarget = event.target instanceof Element ? event.target.closest('[data-hinge-id]') : null
    const hingeId = hingeTarget?.getAttribute('data-hinge-id') ?? null
    if (hingeId) {
      setSelectedHingeId(hingeId)
      setSelectedPanelId(null)
      return
    }

    const panelTarget = event.target instanceof Element ? event.target.closest('[data-panel-id]') : null
    const panelId = panelTarget?.getAttribute('data-panel-id') ?? null
    setSelectedPanelId(panelId)
    setSelectedHingeId(null)
    if (panelId) {
      const panel = project.panels.find((item) => item.id === panelId)
      if (panel) {
        dragState.current = {
          panelId,
          start: snapPoint(pointerToPage(event), project, snapEnabled, panelId),
          vertices: panel.vertices,
        }
        event.currentTarget.setPointerCapture(event.pointerId)
      }
    }
  }

  const handlePointerMove = (event: React.PointerEvent<SVGSVGElement>) => {
    if (tool !== 'select') return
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
    if (tool !== 'select') return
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
    setDraftHingeStartPanelId(null)
  }

  const updateProjectName = (projectName: string) => {
    publishProject({ ...project, projectName })
  }

  const updatePanelVertex = (index: number, axis: keyof Point, value: string) => {
    if (!selectedPanel) return false
    const coordinate = Number(value)
    if (value.trim() === '' || !Number.isFinite(coordinate)) {
      setStatus('Enter a finite coordinate')
      return false
    }

    const vertices = selectedPanel.vertices.map((vertex, vertexIndex) =>
      vertexIndex === index ? { ...vertex, [axis]: coordinate } : vertex)
    if (!isValidPanel(vertices)) {
      setStatus('A panel must have at least three points and a valid, non-zero area')
      return false
    }
    if (coordinate === selectedPanel.vertices[index][axis]) return true

    publishProject({
      ...project,
      panels: project.panels.map((panel) => panel.id === selectedPanel.id
        ? { ...panel, vertices }
        : panel),
    })
    return true
  }

  const setActiveTool = (nextTool: Tool) => {
    setTool(nextTool)
    setDraftVertices([])
    setDraftLineStart(null)
    setDraftHingeStartPanelId(null)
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

  const updateHinge = (hingeId: string, updater: (hinge: HingeData) => HingeData) => {
    publishProject({
      ...project,
      hinges: project.hinges.map((hinge) => hinge.id === hingeId ? updater(hinge) : hinge),
    })
  }

  const updateSelectedHingeAngle = (value: string) => {
    if (!selectedHinge) return
    const angle = Number(value)
    if (!Number.isFinite(angle)) return
    const clamped = Math.max(selectedHinge.minimumFoldAngleDegrees, Math.min(selectedHinge.maximumFoldAngleDegrees, angle))
    updateHinge(selectedHinge.id, (hinge) => ({ ...hinge, foldAngleDegrees: clamped }))
  }

  const updateSelectedHingeFoldType = (value: string) => {
    if (!selectedHinge) return
    const foldType = resolveFoldType(value)
    updateHinge(selectedHinge.id, (hinge) => ({ ...hinge, foldType }))
  }

  const panelsToRender = project.panels.map((panel) =>
    dragPreview?.panelId === panel.id ? { ...panel, vertices: dragPreview.vertices } : panel)
  const previewTransforms = viewMode === '3d' && preview?.key === foldKey ? preview.transforms : noTransforms
  const foldMessage = !window.chrome?.webview
    ? 'Fold preview is available in the Windows desktop app.'
    : !parentPanel || !childPanel
      ? 'Choose a fixed panel and a folding panel.'
      : parentPanel.id === childPanel.id
        ? 'Choose two different panels.'
        : commonEdges.length !== 1
          ? 'Panels must share exactly one complete edge.'
          : (previewError?.key === foldKey ? previewError.error : '') ||
            (preview?.key === foldKey ? 'Preview only; the project is unchanged.' : 'Calculating preview…')

  const statusText = kinematicWarnings.length > 0
    ? `Kinematics warning: ${kinematicWarnings[0]}`
    : draftHingeStartPanelId
      ? 'Select the second panel that shares an edge with the first'
      : status

  return (
    <main className="workspace">
      <header className="topbar">
        <div className="brand"><span className="brand-mark">P</span> PopUpBook Studio</div>
        <nav className="tools" aria-label="Editor tools">
          <button className={`tool ${tool === 'select' ? 'active' : ''}`} type="button" onClick={() => setActiveTool('select')}>Select</button>
          <button className={`tool ${tool === 'panel' ? 'active' : ''}`} type="button" onClick={() => setActiveTool('panel')}>Panel</button>
          <button className={`tool ${tool === 'cut' ? 'active' : ''}`} type="button" onClick={() => setActiveTool('cut')}>Cut</button>
          <button className={`tool ${tool === 'crease' ? 'active' : ''}`} type="button" onClick={() => setActiveTool('crease')}>Crease</button>
          <button className={`tool ${tool === 'hinge' ? 'active' : ''}`} type="button" onClick={() => setActiveTool('hinge')}>Hinge</button>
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
          <label className="layer-option"><input type="checkbox" checked={visibleLayers.hinges} onChange={() => toggleLayer('hinges')} /><span className="layer-swatch hinge-swatch" />Hinge axes</label>
          <label className="layer-option"><input type="checkbox" checked={visibleLayers.cuts} onChange={() => toggleLayer('cuts')} /><span className="layer-swatch cut-swatch" />Cut lines</label>
          <label className="layer-option"><input type="checkbox" checked={visibleLayers.creases} onChange={() => toggleLayer('creases')} /><span className="layer-swatch crease-swatch" />Crease lines</label>
          <div className="section-label library-label">SNAPPING</div>
          <label className="layer-option snap-option"><input type="checkbox" checked={snapEnabled} onChange={() => setSnapEnabled((enabled) => !enabled)} />Grid, vertices, and edges</label>
          <div className="section-label library-label">DESIGN</div>
          <div className="design-count">{project.panels.length} panels<br />{project.hinges.length} hinges · {project.cutLines.length} cuts · {project.creaseLines.length} creases</div>
        </aside>

        <section className="canvas-area" aria-label="Design canvas">
          <div className="canvas-toolbar">
            <span>{viewMode === '2d' ? '2D EDITOR' : '3D VIEWPORT'} <span className="tool-hint">{viewMode === '3d' ? 'Drag to orbit · Scroll to zoom' : tool === 'panel' ? 'Click points, then press Enter to finish' : tool === 'hinge' ? 'Click two adjacent panels to create a hinge' : tool === 'cut' || tool === 'crease' ? 'Click two points to draw a line' : 'Select and drag panels to move them'}</span></span>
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
                  hinges={project.hinges}
                  selectedPanelId={selectedPanelId}
                  selectedHingeId={selectedHingeId}
                  onSelectPanel={(panelId) => {
                    setSelectedPanelId(panelId)
                    if (panelId) setSelectedHingeId(null)
                  }}
                  onSelectHinge={(hingeId) => {
                    setSelectedHingeId(hingeId)
                    if (hingeId) setSelectedPanelId(null)
                  }}
                  transforms={previewTransforms}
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
                  {visibleLayers.hinges && project.hinges.map((hinge) => (
                    <line
                      key={hinge.id}
                      data-hinge-id={hinge.id}
                      x1={hinge.startPoint.x}
                      y1={hinge.startPoint.y}
                      x2={hinge.endPoint.x}
                      y2={hinge.endPoint.y}
                      className={`hinge-line ${selectedHingeId === hinge.id ? 'selected' : ''}`}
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
          <footer className={`statusbar ${kinematicWarnings.length > 0 ? 'status-warning' : ''}`}>
            <span className="status-dot" />
            {statusText}
            {kinematicWarnings.length > 1 && <span className="status-extra">+{kinematicWarnings.length - 1} more</span>}
            <span className="status-right">Units: mm <i /> Zoom: 100%</span>
          </footer>
        </section>

        <aside className="sidebar properties">
          <div className="section-label">PROJECT SETTINGS</div>
          <label className="field-label" htmlFor="project-name">Name</label>
          <input id="project-name" value={project.projectName} onChange={(event) => updateProjectName(event.target.value)} />
          {viewMode === '3d' && (
            <section className="fold-controls" aria-label="Single-hinge fold preview">
              <div className="section-label page-label">SINGLE-HINGE PREVIEW</div>
              <label className="field-label" htmlFor="fixed-panel">Fixed panel</label>
              <select id="fixed-panel" value={parentPanel?.id ?? ''} onChange={(event) => setParentPanelId(event.target.value)}>
                <option value="">Choose panel</option>
                {project.panels.map((panel, index) => <option key={panel.id} value={panel.id}>Panel {index + 1} ({panel.id.slice(0, 8)})</option>)}
              </select>
              <label className="field-label" htmlFor="folding-panel">Folding panel</label>
              <select id="folding-panel" value={childPanel?.id ?? ''} onChange={(event) => setChildPanelId(event.target.value)}>
                <option value="">Choose panel</option>
                {project.panels.map((panel, index) => <option key={panel.id} value={panel.id}>Panel {index + 1} ({panel.id.slice(0, 8)})</option>)}
              </select>
              <label className="field-label" htmlFor="fold-angle">Fold angle: {foldAngle}°</label>
              <input id="fold-angle" type="range" min="-180" max="180" step="1" value={foldAngle} onChange={(event) => setFoldAngle(Number(event.target.value))} />
              <div className="properties-hint" role="status">{foldMessage}</div>
            </section>
          )}
          {selectedPanel ? (
            <>
              <div className="section-label page-label">SELECTED PANEL</div>
              <div className="selected-id">{selectedPanel.id.slice(0, 8)}</div>
              <div className="vertex-table">
                <div className="vertex-heading"><span>VERTEX</span><span>X (mm)</span><span>Y (mm)</span></div>
                {selectedPanel.vertices.map((vertex, index) => (
                  <div className="vertex-row" key={`${selectedPanel.id}-${index}`}>
                    <span>{index + 1}</span>
                    <CoordinateInput key={`x-${vertex.x}`} label={`Vertex ${index + 1} X coordinate`} value={vertex.x} onCommit={(value) => updatePanelVertex(index, 'x', value)} />
                    <CoordinateInput key={`y-${vertex.y}`} label={`Vertex ${index + 1} Y coordinate`} value={vertex.y} onCommit={(value) => updatePanelVertex(index, 'y', value)} />
                  </div>
                ))}
              </div>
              <button className="delete-button" type="button" onClick={() => {
                publishProject({
                  ...project,
                  panels: project.panels.filter((panel) => panel.id !== selectedPanel.id),
                  hinges: project.hinges.filter((hinge) => hinge.panelAId !== selectedPanel.id && hinge.panelBId !== selectedPanel.id),
                })
                setSelectedPanelId(null)
                setSelectedHingeId(null)
              }}>Delete panel</button>
            </>
          ) : selectedHinge ? (
            <>
              <div className="section-label page-label">SELECTED HINGE</div>
              <div className="selected-id">{selectedHinge.id.slice(0, 8)}</div>

              <label className="field-label" htmlFor="hinge-fold-type">Fold type</label>
              <select id="hinge-fold-type" value={selectedHinge.foldType} onChange={(event) => updateSelectedHingeFoldType(event.target.value)}>
                <option value="Neutral">Neutral</option>
                <option value="Valley">Valley</option>
                <option value="Mountain">Mountain</option>
              </select>

              <label className="field-label" htmlFor="hinge-angle">Fold angle (deg)</label>
              <input
                id="hinge-angle"
                type="range"
                min={selectedHinge.minimumFoldAngleDegrees}
                max={selectedHinge.maximumFoldAngleDegrees}
                step="1"
                value={selectedHinge.foldAngleDegrees}
                onChange={(event) => updateSelectedHingeAngle(event.target.value)}
              />
              <input
                aria-label="Fold angle"
                type="number"
                step="1"
                value={selectedHinge.foldAngleDegrees}
                onChange={(event) => updateSelectedHingeAngle(event.target.value)}
              />

              <button className="delete-button" type="button" onClick={() => {
                publishProject({ ...project, hinges: project.hinges.filter((hinge) => hinge.id !== selectedHinge.id) })
                setSelectedHingeId(null)
              }}>Delete hinge</button>
            </>
          ) : (
            <>
              <div className="section-label page-label">PAGE</div>
              <label className="field-label" htmlFor="page-width">Width (mm)</label>
              <input id="page-width" value={project.page.width} readOnly />
              <label className="field-label" htmlFor="page-height">Height (mm)</label>
              <input id="page-height" value={project.page.height} readOnly />
              <div className="properties-hint">Choose Hinge and click two adjacent panels. In 3D, fold by changing hinge angle.</div>
            </>
          )}
        </aside>
      </div>
    </main>
  )
}

export default App
