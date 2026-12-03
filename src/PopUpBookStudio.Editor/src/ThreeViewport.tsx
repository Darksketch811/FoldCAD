import { useEffect, useRef } from 'react'
import * as THREE from 'three'
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js'
import { viewportTransform, type PanelTransforms } from './foldPreview'
import { type PanelData } from './editorGeometry'

type ThreeViewportProps = {
  width: number
  height: number
  panels: PanelData[]
  selectedPanelId: string | null
  onSelectPanel: (panelId: string | null) => void
  transforms: PanelTransforms
}

export default function ThreeViewport({ width, height, panels, selectedPanelId, onSelectPanel, transforms }: ThreeViewportProps) {
  const containerRef = useRef<HTMLDivElement>(null)
  const sceneRef = useRef<THREE.Scene | null>(null)
  const meshesRef = useRef<THREE.Mesh[]>([])
  const selectRef = useRef(onSelectPanel)

  useEffect(() => {
    selectRef.current = onSelectPanel
  }, [onSelectPanel])

  useEffect(() => {
    const container = containerRef.current
    if (!container) return

    const scene = new THREE.Scene()
    scene.background = new THREE.Color('#191b22')
    sceneRef.current = scene

    const camera = new THREE.PerspectiveCamera(35, 1, 0.1, 5000)
    camera.position.set(width * 0.75, height * 0.75, height * 1.25)
    const renderer = new THREE.WebGLRenderer({ antialias: true })
    renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2))
    renderer.outputColorSpace = THREE.SRGBColorSpace
    container.appendChild(renderer.domElement)

    const controls = new OrbitControls(camera, renderer.domElement)
    controls.enableDamping = true
    controls.target.set(width / 2, 0, height / 2)
    scene.add(new THREE.HemisphereLight('#ffffff', '#6f7482', 2.2))
    const keyLight = new THREE.DirectionalLight('#ffffff', 2.5)
    keyLight.position.set(width, height, height)
    scene.add(keyLight)

    const grid = new THREE.GridHelper(Math.max(width, height) * 1.5, 30, '#4b505b', '#30343d')
    grid.position.set(width / 2, -0.25, height / 2)
    scene.add(grid)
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
      const hit = raycaster.intersectObjects(meshesRef.current, false)[0]
      selectRef.current(hit ? (hit.object.userData.panelId as string) : null)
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
      grid.geometry.dispose()
      if (Array.isArray(grid.material)) grid.material.forEach((material) => material.dispose())
      else grid.material.dispose()
      renderer.dispose()
      renderer.domElement.remove()
      sceneRef.current = null
    }
  }, [width, height])

  useEffect(() => {
    const scene = sceneRef.current
    if (!scene) return
    const groups: THREE.Group[] = []
    const meshes: THREE.Mesh[] = []

    for (const panel of panels) {
      if (panel.vertices.length < 3) continue
      const shape = new THREE.Shape()
      shape.moveTo(panel.vertices[0].x, panel.vertices[0].y)
      for (let index = 1; index < panel.vertices.length; index++) {
        shape.lineTo(panel.vertices[index].x, panel.vertices[index].y)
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
      const edges = new THREE.LineSegments(
        new THREE.EdgesGeometry(geometry),
        new THREE.LineBasicMaterial({ color: isSelected ? '#ffb09a' : '#7f503d' }),
      )
      const group = new THREE.Group()
      group.add(mesh, edges)
      if (transforms[panel.id]) {
        group.matrix.copy(viewportTransform(transforms[panel.id]))
        group.matrixAutoUpdate = false
      }
      scene.add(group)
      groups.push(group)
      meshes.push(mesh)
    }
    meshesRef.current = meshes

    return () => {
      meshesRef.current = []
      for (const group of groups) {
        scene.remove(group)
        const mesh = group.children[0] as THREE.Mesh<THREE.BufferGeometry, THREE.Material>
        const edges = group.children[1] as THREE.LineSegments<THREE.BufferGeometry, THREE.Material>
        mesh.geometry.dispose()
        mesh.material.dispose()
        edges.geometry.dispose()
        edges.material.dispose()
      }
    }
  }, [width, height, panels, selectedPanelId, transforms])

  return <div ref={containerRef} className="three-viewport" aria-label="3D design viewport" />
}
