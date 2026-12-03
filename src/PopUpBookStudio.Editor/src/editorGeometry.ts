export type Point = { x: number; y: number }

export type PanelData = { id: string; vertices: Point[] }

export type SnapProject = {
  page: { width: number; height: number }
  panels: PanelData[]
}

export const gridSize = 5
export const snapDistance = 3

export function distance(first: Point, second: Point) {
  return Math.hypot(first.x - second.x, first.y - second.y)
}

export function snapPoint(
  point: Point,
  project: SnapProject,
  enabled: boolean,
  excludedPanelId?: string,
): Point {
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

      const edgeLengthSquared =
        (end.x - start.x) ** 2 + (end.y - start.y) ** 2 || 1
      const edgeAmount = Math.max(
        0,
        Math.min(
          1,
          ((point.x - start.x) * (end.x - start.x) +
            (point.y - start.y) * (end.y - start.y)) /
            edgeLengthSquared,
        ),
      )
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

export function polygonArea(vertices: Point[]) {
  return Math.abs(
    vertices.reduce((sum, point, index) => {
      const next = vertices[(index + 1) % vertices.length]
      return sum + point.x * next.y - next.x * point.y
    }, 0) / 2,
  )
}

function cross(first: Point, second: Point, third: Point) {
  return (
    (second.x - first.x) * (third.y - first.y) -
    (second.y - first.y) * (third.x - first.x)
  )
}

function onSegment(first: Point, second: Point, point: Point) {
  return (
    Math.abs(cross(first, second, point)) < 1e-8 &&
    point.x >= Math.min(first.x, second.x) - 1e-8 &&
    point.x <= Math.max(first.x, second.x) + 1e-8 &&
    point.y >= Math.min(first.y, second.y) - 1e-8 &&
    point.y <= Math.max(first.y, second.y) + 1e-8
  )
}

export function segmentsIntersect(a: Point, b: Point, c: Point, d: Point) {
  const firstSide = cross(a, b, c)
  const secondSide = cross(a, b, d)
  const thirdSide = cross(c, d, a)
  const fourthSide = cross(c, d, b)

  return (
    (firstSide * secondSide < 0 && thirdSide * fourthSide < 0) ||
    onSegment(a, b, c) ||
    onSegment(a, b, d) ||
    onSegment(c, d, a) ||
    onSegment(c, d, b)
  )
}

export function hasSelfIntersections(vertices: Point[]) {
  for (let first = 0; first < vertices.length; first++) {
    const firstNext = (first + 1) % vertices.length
    for (let second = first + 1; second < vertices.length; second++) {
      const secondNext = (second + 1) % vertices.length
      if (firstNext === second || secondNext === first) continue
      if (
        segmentsIntersect(
          vertices[first],
          vertices[firstNext],
          vertices[second],
          vertices[secondNext],
        )
      ) {
        return true
      }
    }
  }
  return false
}

export function isValidPanel(vertices: Point[]) {
  return vertices.length >= 3 &&
    vertices.every((point, index) =>
      Number.isFinite(point.x) && Number.isFinite(point.y) &&
      distance(point, vertices[(index + 1) % vertices.length]) > 1e-9) &&
    polygonArea(vertices) >= 0.01 &&
    !hasSelfIntersections(vertices)
}
