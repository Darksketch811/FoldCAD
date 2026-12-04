import { describe, expect, it } from 'vitest'
import * as THREE from 'three'
import { sharedEdges, viewportTransform } from './foldPreview'

describe('fold preview', () => {
  const parent = {
    id: 'parent',
    vertices: [{ x: 0, y: 0 }, { x: 1, y: 0 }, { x: 1, y: 1 }, { x: 0, y: 1 }],
  }
  const child = {
    id: 'child',
    vertices: [{ x: 1, y: 0 }, { x: 2, y: 0 }, { x: 2, y: 1 }, { x: 1, y: 1 }],
  }

  it('finds a shared edge regardless of edge direction and rejects nonmatching edges', () => {
    expect(sharedEdges(parent, child)).toEqual([{ start: { x: 1, y: 0 }, end: { x: 1, y: 1 } }])
    expect(sharedEdges(parent, { ...child, vertices: [...child.vertices].reverse() })).toHaveLength(1)
    expect(sharedEdges(parent, {
      ...child,
      vertices: child.vertices.map((point) => ({ x: point.x + 2, y: point.y })),
    })).toHaveLength(0)
  })

  it('maps a geometry-space hinge rotation into the viewport coordinate system', () => {
    const rotation = new THREE.Matrix4().makeRotationY(Math.PI / 2)
    const transform = new THREE.Matrix4().makeTranslation(1, 0, 0)
      .multiply(rotation)
      .multiply(new THREE.Matrix4().makeTranslation(-1, 0, 0))
    const elements = transform.elements
    const rowMajor = [
      elements[0], elements[4], elements[8], elements[12],
      elements[1], elements[5], elements[9], elements[13],
      elements[2], elements[6], elements[10], elements[14],
      elements[3], elements[7], elements[11], elements[15],
    ]

    const point = new THREE.Vector3(2, 0, 0).applyMatrix4(viewportTransform(rowMajor))
    expect(point.x).toBeCloseTo(1)
    expect(point.y).toBeCloseTo(1)
    expect(point.z).toBeCloseTo(0)
    expect(() => viewportTransform([1, 2])).toThrow('invalid panel transform')
  })
})
