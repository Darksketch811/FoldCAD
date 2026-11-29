import { useEffect, useRef } from 'react'
import * as THREE from 'three'
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js'

type Point = { x: number; y: number }
type PanelData = { id: string; vertices: Point[] }

type ThreeViewportProps = {
  width: number
  height: number
  panels: PanelData[]
  selectedPanelId: string | null
  onSelectPanel: (panelId: string | null) => void
}

export default function ThreeViewport({ width, height, panels, selectedPanelId, onSelectPanel }: ThreeViewportProps) {
  const containerRef = useRef<HTMLDivElement>(null)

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
    controls.target.set(width / 2, 0, height / 2)

    scene.add(new THREE.HemisphereLight('#ffffff', '#6f7482', 2.2))
    const keyLight = new THREE.DirectionalLight('#ffffff', 2.5)
    keyLight.position.set(width, height, height)
    scene.add(keyLight)

    const grid = new THREE.GridHelper(Math.max(width, height) * 1.5, 30, '#4b505b', '#30343d')
    grid.position.set(width / 2, -0.25, height / 2)
    scene.add(grid)

    const panelMeshes = new Map<string, THREE.Mesh>()
    const panelEdges = new Map<string, THREE.LineSegments>()
    const raycaster = new THREE.Raycaster()
    const pointer = new THREE.Vector2()

    const rebuildPanels = () => {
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

      for (const panel of panels) {
        if (panel.vertices.length < 3) continue

        const shape = new THREE.Shape()
        shape.moveTo(panel.vertices[0].x - width / 2, panel.vertices[0].y - height / 2)
        for (let index = 1; index < panel.vertices.length; index++) {
          shape.lineTo(panel.vertices[index].x - width / 2, panel.vertices[index].y - height / 2)
        }
        shape.closePath()

        const geometry = new THREE.ShapeGeometry(shape)
        geometry.rotateX(-Math.PI / 2)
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
        mesh.position.z = 0
        mesh.userData.panelId = panel.id
        scene.add(mesh)
        panelMeshes.set(panel.id, mesh)

        const edges = new THREE.LineSegments(
          new THREE.EdgesGeometry(geometry),
          new THREE.LineBasicMaterial({ color: isSelected ? '#ffb09a' : '#7f503d' }),
        )
        edges.position.copy(mesh.position)
        edges.userData.panelId = panel.id
        scene.add(edges)
        panelEdges.set(panel.id, edges)
      }
    }

    rebuildPanels()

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
      const hit = raycaster.intersectObjects([...panelMeshes.values()], false)[0]
      onSelectPanel(hit ? (hit.object.userData.panelId as string) : null)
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
      renderer.dispose()
      renderer.domElement.remove()
    }
  }, [width, height, panels, selectedPanelId, onSelectPanel])

  return <div ref={containerRef} className="three-viewport" aria-label="3D design viewport" />
}
