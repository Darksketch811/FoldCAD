import { useEffect, useRef } from 'react'
import * as THREE from 'three'
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js'
import { viewportTransform, type PanelTransforms } from './foldPreview'
import { type PanelData, type Point } from './editorGeometry'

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

type ThreeViewportProps = {
  width: number
  height: number
  panels: PanelData[]
  hinges: HingeData[]
  selectedPanelId: string | null
  selectedHingeId: string | null
  onSelectPanel: (panelId: string | null) => void
  onSelectHinge: (hingeId: string | null) => void
  transforms: PanelTransforms
}

function resolveSignedAngle(hinge: HingeData) {
  const clamped = Math.max(hinge.minimumFoldAngleDegrees, Math.min(hinge.maximumFoldAngleDegrees, hinge.foldAngleDegrees))
  if (hinge.foldType === 'Mountain') return -Math.abs(clamped)
  if (hinge.foldType === 'Valley') return Math.abs(clamped)
  return clamped
}

function buildPanelTransforms(panels: PanelData[], hinges: HingeData[], width: number, height: number) {
  const transformByPanel = new Map<string, THREE.Matrix4>()
  if (panels.length === 0) return transformByPanel

  const panelIds = new Set(panels.map((panel) => panel.id))
  const adjacency = new Map<string, HingeData[]>()
  for (const hinge of hinges) {
    if (!panelIds.has(hinge.panelAId) || !panelIds.has(hinge.panelBId) || hinge.panelAId === hinge.panelBId) continue
    const first = adjacency.get(hinge.panelAId)
    if (first) first.push(hinge)
    else adjacency.set(hinge.panelAId, [hinge])

    const second = adjacency.get(hinge.panelBId)
    if (second) second.push(hinge)
    else adjacency.set(hinge.panelBId, [hinge])
  }

  const baseId = panels[0].id
  transformByPanel.set(baseId, new THREE.Matrix4().identity())
  const queue = [baseId]

  while (queue.length > 0) {
    const parentId = queue.shift()!
    const parentTransform = transformByPanel.get(parentId)
    if (!parentTransform) continue

    const parentHinges = adjacency.get(parentId) ?? []
    for (const hinge of parentHinges) {
      const neighborId = hinge.panelAId === parentId ? hinge.panelBId : hinge.panelAId
      if (transformByPanel.has(neighborId)) continue

      const axisStart = new THREE.Vector3(hinge.startPoint.x - width / 2, 0, hinge.startPoint.y - height / 2)
      const axisEnd = new THREE.Vector3(hinge.endPoint.x - width / 2, 0, hinge.endPoint.y - height / 2)
      const axis = axisEnd.clone().sub(axisStart)
      if (axis.lengthSq() < 1e-12) continue
      axis.normalize()

      const angle = THREE.MathUtils.degToRad(resolveSignedAngle(hinge) * (parentId === hinge.panelAId ? 1 : -1))
      const pivotToOrigin = new THREE.Matrix4().makeTranslation(-axisStart.x, -axisStart.y, -axisStart.z)
      const rotation = new THREE.Matrix4().makeRotationAxis(axis, angle)
      const originToPivot = new THREE.Matrix4().makeTranslation(axisStart.x, axisStart.y, axisStart.z)
      const hingeRotation = new THREE.Matrix4().multiplyMatrices(originToPivot, rotation).multiply(pivotToOrigin)
      const neighborTransform = parentTransform.clone().multiply(hingeRotation)

      transformByPanel.set(neighborId, neighborTransform)
      queue.push(neighborId)
    }
  }

  return transformByPanel
}

export default function ThreeViewport({
  width,
  height,
  panels,
  hinges,
  selectedPanelId,
  selectedHingeId,
  onSelectPanel,
  onSelectHinge,
  transforms,
}: ThreeViewportProps) {
  const containerRef = useRef<HTMLDivElement>(null)
  const selectRef = useRef(onSelectPanel)
  const selectHingeRef = useRef(onSelectHinge)

  useEffect(() => {
    selectRef.current = onSelectPanel
    selectHingeRef.current = onSelectHinge
  }, [onSelectPanel, onSelectHinge])

  useEffect(() => {
    const container = containerRef.current
    if (!container) return

    const scene = new THREE.Scene()
    scene.background = new THREE.Color('#191b22')

    const camera = new THREE.PerspectiveCamera(35, 1, 0.1, 5000)
    camera.position.set(width * 0.75, height * 0.75, height * 1.25)
    const renderer = new THREE.WebGLRenderer({ antialias: true })
    renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2))
    renderer.outputColorSpace = THREE.SRGBColorSpace
    container.appendChild(renderer.domElement)

    const controls = new OrbitControls(camera, renderer.domElement)
    controls.enableDamping = true
    controls.target.set(0, 0, 0)

    scene.add(new THREE.HemisphereLight('#ffffff', '#6f7482', 2.2))
    const keyLight = new THREE.DirectionalLight('#ffffff', 2.5)
    keyLight.position.set(width, height, height)
    scene.add(keyLight)

    const pageGeometry = new THREE.BoxGeometry(width, 0.35, height)
    const pageMaterial = new THREE.MeshStandardMaterial({
      color: '#f7f5ef',
      roughness: 0.88,
      metalness: 0,
      side: THREE.DoubleSide,
    })
    const page = new THREE.Mesh(pageGeometry, pageMaterial)
    page.position.set(0, -0.42, 0)
    page.name = 'paper-page'
    scene.add(page)

    const grid = new THREE.GridHelper(Math.max(width, height) * 1.5, 30, '#4b505b', '#30343d')
    grid.position.set(0, -0.23, 0)
    scene.add(grid)

    const panelMeshes = new Map<string, THREE.Mesh>()
    const panelEdges = new Map<string, THREE.LineSegments>()
    const hingeLines = new Map<string, THREE.Line>()
    const hingeHitMeshes = new Map<string, THREE.Mesh>()

    const rebuildPanels = () => {
      for (const hingeLine of hingeLines.values()) {
        scene.remove(hingeLine)
        hingeLine.geometry.dispose()
        if (Array.isArray(hingeLine.material)) hingeLine.material.forEach((material) => material.dispose())
        else hingeLine.material.dispose()
      }
      hingeLines.clear()

      for (const hitMesh of hingeHitMeshes.values()) {
        scene.remove(hitMesh)
        hitMesh.geometry.dispose()
        if (Array.isArray(hitMesh.material)) hitMesh.material.forEach((material) => material.dispose())
        else hitMesh.material.dispose()
      }
      hingeHitMeshes.clear()

      for (const edges of panelEdges.values()) {
        scene.remove(edges)
        edges.geometry.dispose()
        if (Array.isArray(edges.material)) edges.material.forEach((material) => material.dispose())
        else edges.material.dispose()
      }
      panelEdges.clear()

      for (const mesh of panelMeshes.values()) {
        scene.remove(mesh)
        mesh.geometry.dispose()
        if (Array.isArray(mesh.material)) mesh.material.forEach((material) => material.dispose())
        else mesh.material.dispose()
      }
      panelMeshes.clear()

      const panelTransforms = buildPanelTransforms(panels, hinges, width, height)
      const toCentered = new THREE.Matrix4().makeTranslation(-width / 2, 0, -height / 2)
      const fromCentered = new THREE.Matrix4().makeTranslation(width / 2, 0, height / 2)
      for (const [panelId, values] of Object.entries(transforms)) {
        panelTransforms.set(
          panelId,
          toCentered.clone().multiply(viewportTransform(values)).multiply(fromCentered),
        )
      }

      for (const panel of panels) {
        if (panel.vertices.length < 3) continue

        const shape = new THREE.Shape()
        shape.moveTo(panel.vertices[0].x - width / 2, panel.vertices[0].y - height / 2)
        for (let index = 1; index < panel.vertices.length; index++) {
          shape.lineTo(panel.vertices[index].x - width / 2, panel.vertices[index].y - height / 2)
        }
        shape.closePath()

        const geometry = new THREE.ShapeGeometry(shape)
        geometry.rotateX(Math.PI / 2)
        const isSelected = panel.id === selectedPanelId
        const material = new THREE.MeshStandardMaterial({
          color: isSelected ? '#d26442' : '#d9a184',
          side: THREE.DoubleSide,
          transparent: true,
          opacity: 0.88,
          roughness: 0.72,
          metalness: 0.05,
        })
        const mesh = new THREE.Mesh(geometry, material)
        mesh.userData.panelId = panel.id
        const transform = panelTransforms.get(panel.id)
        if (transform) {
          mesh.matrixAutoUpdate = false
          mesh.matrix.copy(transform)
          mesh.matrixWorldNeedsUpdate = true
        }
        scene.add(mesh)
        panelMeshes.set(panel.id, mesh)

        const edges = new THREE.LineSegments(
          new THREE.EdgesGeometry(geometry),
          new THREE.LineBasicMaterial({ color: isSelected ? '#ffb09a' : '#7f503d' }),
        )
        edges.userData.panelId = panel.id
        if (transform) {
          edges.matrixAutoUpdate = false
          edges.matrix.copy(transform)
          edges.matrixWorldNeedsUpdate = true
        }
        scene.add(edges)
        panelEdges.set(panel.id, edges)
      }

      for (const hinge of hinges) {
        const start = new THREE.Vector3(hinge.startPoint.x - width / 2, 0.02, height / 2 - hinge.startPoint.y)
        const end = new THREE.Vector3(hinge.endPoint.x - width / 2, 0.02, height / 2 - hinge.endPoint.y)
        const hingeTransform = transforms.get(hinge.panelAId)
        if (hingeTransform) {
          start.applyMatrix4(hingeTransform)
          end.applyMatrix4(hingeTransform)
        }
        const points = [start, end]
        const hingeMaterial = new THREE.LineBasicMaterial({ color: hinge.id === selectedHingeId ? '#ffd99c' : '#f0bf6b' })
        const hingeLine = new THREE.Line(new THREE.BufferGeometry().setFromPoints(points), hingeMaterial)
        hingeLine.userData.hingeId = hinge.id
        scene.add(hingeLine)
        hingeLines.set(hinge.id, hingeLine)

        const midpoint = start.clone().add(end).multiplyScalar(0.5)
        const length = start.distanceTo(end)
        const hitGeometry = new THREE.CylinderGeometry(0.08, 0.08, Math.max(length, 0.1), 6)
        const hitMaterial = new THREE.MeshBasicMaterial({ transparent: true, opacity: 0 })
        const hitMesh = new THREE.Mesh(hitGeometry, hitMaterial)
        hitMesh.position.copy(midpoint)
        const direction = end.clone().sub(start).normalize()
        hitMesh.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), direction)
        hitMesh.userData.hingeId = hinge.id
        scene.add(hitMesh)
        hingeHitMeshes.set(hinge.id, hitMesh)
      }
    }

    rebuildPanels()

    const raycaster = new THREE.Raycaster()
    const pointer = new THREE.Vector2()
    const handleResize = () => {
      const { width: displayWidth, height: displayHeight } = container.getBoundingClientRect()
      if (displayWidth === 0 || displayHeight === 0) return
      camera.aspect = displayWidth / displayHeight
      camera.updateProjectionMatrix()
      renderer.setSize(displayWidth, displayHeight, false)
    }

    const handlePointerDown = (event: PointerEvent) => {
      const rect = renderer.domElement.getBoundingClientRect()
      pointer.x = ((event.clientX - rect.left) / rect.width) * 2 - 1
      pointer.y = -((event.clientY - rect.top) / rect.height) * 2 + 1
      raycaster.setFromCamera(pointer, camera)
      const hingeHit = raycaster.intersectObjects([...hingeHitMeshes.values()], false)[0]
      if (hingeHit?.object.userData.hingeId) {
        selectHingeRef.current(hingeHit.object.userData.hingeId as string)
        selectRef.current(null)
        return
      }

      const panelHit = raycaster.intersectObjects([...panelMeshes.values()], false)[0]
      selectRef.current(panelHit ? (panelHit.object.userData.panelId as string) : null)
      selectHingeRef.current(null)
    }

    renderer.domElement.addEventListener('pointerdown', handlePointerDown)
    const resizeObserver = new ResizeObserver(handleResize)
    resizeObserver.observe(container)
    handleResize()

    let animationFrame = 0
    const animate = () => {
      controls.update()
      renderer.render(scene, camera)
      animationFrame = requestAnimationFrame(animate)
    }
    animate()

    return () => {
      cancelAnimationFrame(animationFrame)
      resizeObserver.disconnect()
      renderer.domElement.removeEventListener('pointerdown', handlePointerDown)
      controls.dispose()
      pageGeometry.dispose()
      pageMaterial.dispose()
      for (const mesh of panelMeshes.values()) {
        mesh.geometry.dispose()
        if (Array.isArray(mesh.material)) mesh.material.forEach((material) => material.dispose())
        else mesh.material.dispose()
      }
      for (const edges of panelEdges.values()) {
        edges.geometry.dispose()
        if (Array.isArray(edges.material)) edges.material.forEach((material) => material.dispose())
        else edges.material.dispose()
      }
      for (const line of hingeLines.values()) {
        line.geometry.dispose()
        if (Array.isArray(line.material)) line.material.forEach((material) => material.dispose())
        else line.material.dispose()
      }
      for (const mesh of hingeHitMeshes.values()) {
        mesh.geometry.dispose()
        if (Array.isArray(mesh.material)) mesh.material.forEach((material) => material.dispose())
        else mesh.material.dispose()
      }
      grid.geometry.dispose()
      if (Array.isArray(grid.material)) grid.material.forEach((material) => material.dispose())
      else grid.material.dispose()
      renderer.dispose()
      renderer.domElement.remove()
    }
  }, [width, height, panels, hinges, selectedPanelId, selectedHingeId, transforms])

  return <div ref={containerRef} className="three-viewport" aria-label="3D design viewport" />
}
