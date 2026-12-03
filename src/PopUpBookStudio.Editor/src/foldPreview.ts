import * as THREE from 'three'
import { distance, type PanelData, type Point } from './editorGeometry'

export type PanelTransforms = Record<string, number[]>

export function sharedEdges(parent: PanelData, child: PanelData): { start: Point; end: Point }[] {
  const edges: { start: Point; end: Point }[] = []
  for (let i = 0; i < parent.vertices.length; i++) {
    const start = parent.vertices[i]
    const end = parent.vertices[(i + 1) % parent.vertices.length]
    for (let j = 0; j < child.vertices.length; j++) {
      const childStart = child.vertices[j]
      const childEnd = child.vertices[(j + 1) % child.vertices.length]
      if ((distance(start, childStart) <= 1e-9 && distance(end, childEnd) <= 1e-9) ||
          (distance(start, childEnd) <= 1e-9 && distance(end, childStart) <= 1e-9)) {
        edges.push({ start, end })
      }
    }
  }
  return edges
}

export function viewportTransform(values: number[]): THREE.Matrix4 {
  if (values.length !== 16 || !values.every(Number.isFinite)) {
    throw new Error('The desktop returned an invalid panel transform.')
  }
  const matrix = new THREE.Matrix4().set(
    values[0], values[1], values[2], values[3],
    values[4], values[5], values[6], values[7],
    values[8], values[9], values[10], values[11],
    values[12], values[13], values[14], values[15],
  )
  const toViewport = new THREE.Matrix4().makeRotationX(Math.PI / 2)
  return toViewport.clone().multiply(matrix).multiply(toViewport.clone().invert())
}
