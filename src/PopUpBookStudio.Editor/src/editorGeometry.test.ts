import { describe, expect, it } from 'vitest'
import {
  hasSelfIntersections,
  polygonArea,
  snapPoint,
  segmentsIntersect,
} from './editorGeometry'

describe('editor geometry', () => {
  it('calculates polygon area independently of winding direction', () => {
    const square = [
      { x: 0, y: 0 },
      { x: 10, y: 0 },
      { x: 10, y: 10 },
      { x: 0, y: 10 },
    ]

    expect(polygonArea(square)).toBe(100)
    expect(polygonArea([...square].reverse())).toBe(100)
  })

  it('rejects bow-tie polygons', () => {
    const bowTie = [
      { x: 0, y: 0 },
      { x: 10, y: 10 },
      { x: 0, y: 10 },
      { x: 10, y: 0 },
    ]

    expect(hasSelfIntersections(bowTie)).toBe(true)
  })

  it('detects crossing and collinear segments', () => {
    expect(
      segmentsIntersect(
        { x: 0, y: 0 },
        { x: 10, y: 10 },
        { x: 0, y: 10 },
        { x: 10, y: 0 },
      ),
    ).toBe(true)
    expect(
      segmentsIntersect(
        { x: 0, y: 0 },
        { x: 10, y: 0 },
        { x: 4, y: 0 },
        { x: 6, y: 0 },
      ),
    ).toBe(true)
  })

  it('snaps to a nearby vertex and otherwise to the grid', () => {
    const project = {
      page: { width: 200, height: 150 },
      panels: [
        {
          id: 'panel-1',
          vertices: [
            { x: 20, y: 20 },
            { x: 40, y: 20 },
            { x: 40, y: 40 },
            { x: 20, y: 40 },
          ],
        },
      ],
    }

    expect(snapPoint({ x: 20, y: 20 }, project, true)).toEqual({
      x: 20,
      y: 20,
    })
    expect(snapPoint({ x: 101.2, y: 74.1 }, project, true)).toEqual({
      x: 100,
      y: 75,
    })
  })

  it('returns the exact point when snapping is disabled', () => {
    const project = { page: { width: 200, height: 150 }, panels: [] }
    expect(snapPoint({ x: 101.2, y: 74.1 }, project, false)).toEqual({
      x: 101.2,
      y: 74.1,
    })
  })
})
