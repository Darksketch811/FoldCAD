import { expect, test, type Page } from '@playwright/test'

async function pagePoint(page: Page, x: number, y: number) {
  const bounds = await page.getByRole('img', { name: 'Pop-up book design page' }).boundingBox()
  if (!bounds) throw new Error('Design page is not visible')
  return { x: bounds.x + bounds.width * x / 200, y: bounds.y + bounds.height * y / 150 }
}

async function clickPoint(page: Page, x: number, y: number) {
  const point = await pagePoint(page, x, y)
  await page.mouse.click(point.x, point.y)
}

async function drawPanel(page: Page) {
  await page.getByRole('button', { name: 'Panel', exact: true }).click()
  for (const [x, y] of [[40, 30], [90, 30], [90, 60], [40, 60]]) {
    await clickPoint(page, x, y)
  }
  await page.keyboard.press('Enter')
}

test.beforeEach(async ({ page }) => {
  await page.goto('/')
})

test('draws, selects, edits and drags a panel without moving it on selection', async ({ page }) => {
  await drawPanel(page)
  const polygon = page.locator('.panel-shape')
  await expect(polygon).toHaveAttribute('points', '40,30 90,30 90,60 40,60')
  await clickPoint(page, 120, 80)
  await expect(page.getByText('SELECTED PANEL')).toHaveCount(0)
  await clickPoint(page, 40.3, 47)
  await expect(page.getByText('SELECTED PANEL')).toBeVisible()
  await expect(polygon).toHaveAttribute('points', '40,30 90,30 90,60 40,60')

  await page.getByRole('spinbutton', { name: 'Vertex 1 X coordinate' }).fill('35')
  await page.getByRole('spinbutton', { name: 'Vertex 1 X coordinate' }).press('Enter')
  await expect(polygon).toHaveAttribute('points', '35,30 90,30 90,60 40,60')

  const start = await pagePoint(page, 65, 45)
  const end = await pagePoint(page, 75, 55)
  await page.mouse.move(start.x, start.y)
  await page.mouse.down()
  await page.mouse.move(end.x, end.y)
  await page.mouse.up()
  await expect(polygon).toHaveAttribute('points', '45,40 100,40 100,70 50,70')
  await page.keyboard.press('Delete')
  await expect(polygon).toHaveCount(0)
})

test('rejects empty or invalid vertex edits without changing the panel', async ({ page }) => {
  await drawPanel(page)
  const polygon = page.locator('.panel-shape')
  const coordinate = page.getByRole('spinbutton', { name: 'Vertex 1 X coordinate' })

  await coordinate.fill('')
  await coordinate.press('Enter')
  await expect(page.getByText('Enter a finite coordinate')).toBeVisible()
  await expect(coordinate).toHaveValue('40')
  await expect(polygon).toHaveAttribute('points', '40,30 90,30 90,60 40,60')

  await coordinate.fill('90')
  await coordinate.press('Enter')
  await expect(page.getByText('A panel must have at least three points and a valid, non-zero area')).toBeVisible()
  await expect(coordinate).toHaveValue('40')
  await expect(polygon).toHaveAttribute('points', '40,30 90,30 90,60 40,60')

  const secondY = page.getByRole('spinbutton', { name: 'Vertex 2 Y coordinate' })
  await secondY.fill('80')
  await secondY.press('Enter')
  await expect(secondY).toHaveValue('30')
  await expect(polygon).toHaveAttribute('points', '40,30 90,30 90,60 40,60')

  await coordinate.fill('-10.5')
  await expect(polygon).toHaveAttribute('points', '40,30 90,30 90,60 40,60')
  await coordinate.press('Enter')
  await expect(polygon).toHaveAttribute('points', '-10.5,30 90,30 90,60 40,60')
})

test('snaps line endpoints and toggles cut and crease layers', async ({ page }) => {
  await drawPanel(page)
  await page.getByRole('button', { name: 'Cut', exact: true }).click()
  await clickPoint(page, 52, 31)
  await clickPoint(page, 122, 76)
  const cut = page.locator('.cut-line')
  await expect(cut).toHaveAttribute('y1', '30')
  await expect(cut).toHaveAttribute('x2', '120')
  await expect(cut).toHaveAttribute('y2', '75')

  await page.getByRole('button', { name: 'Crease', exact: true }).click()
  await clickPoint(page, 105, 90)
  await clickPoint(page, 140, 90)
  await expect(page.locator('.crease-line')).toHaveCount(1)
  await page.getByRole('checkbox', { name: 'Cut lines' }).uncheck()
  await expect(cut).toHaveCount(0)
  await page.getByRole('checkbox', { name: 'Cut lines' }).check()
  await expect(cut).toHaveCount(1)
})

test('rejects invalid polygons and Escape cancels the draft', async ({ page }) => {
  await page.getByRole('button', { name: 'Panel', exact: true }).click()
  for (const [x, y] of [[30, 30], [80, 80], [30, 80], [80, 30]]) {
    await clickPoint(page, x, y)
  }
  await page.keyboard.press('Enter')
  await expect(page.getByText('A panel must have at least three points and a valid, non-zero area')).toBeVisible()
  await expect(page.locator('.panel-shape')).toHaveCount(0)
  await page.keyboard.press('Escape')
  await expect(page.locator('.drawing-preview')).toHaveCount(0)
})

test('marks a recovered project as unsaved', async ({ page }) => {
  await page.addInitScript(() => {
    Object.defineProperty(window, 'chrome', {
      configurable: true,
      value: {
        webview: {
          postMessage: () => {},
          addEventListener: (_type: string, listener: EventListener) =>
            window.addEventListener('desktop-message', listener),
          removeEventListener: (_type: string, listener: EventListener) =>
            window.removeEventListener('desktop-message', listener),
        },
      },
    })
  })
  await page.reload()
  await page.evaluate(() => {
    window.dispatchEvent(new MessageEvent('desktop-message', {
      data: {
        version: 1,
        type: 'LOAD_PROJECT',
        isDirty: true,
        payload: {
          projectVersion: '1.0',
          projectName: 'Recovered project',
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
        },
      },
    }))
  })
  await expect(page.getByRole('textbox', { name: 'Name' })).toHaveValue('Recovered project')
  await expect(page.getByText('Unsaved changes')).toBeVisible()
})

test('requests a transient fold preview and ignores stale solver replies', async ({ page }) => {
  await page.addInitScript(() => {
    const messages: { type: string; payload: Record<string, unknown> }[] = []
    Object.defineProperty(window, '__editorMessages', { value: messages })
    Object.defineProperty(window, 'chrome', {
      configurable: true,
      value: {
        webview: {
          postMessage: (message: { type: string; payload: Record<string, unknown> }) => messages.push(message),
          addEventListener: (_type: string, listener: EventListener) =>
            window.addEventListener('desktop-message', listener),
          removeEventListener: (_type: string, listener: EventListener) =>
            window.removeEventListener('desktop-message', listener),
        },
      },
    })
  })
  await page.reload()
  await page.evaluate(() => {
    window.dispatchEvent(new MessageEvent('desktop-message', {
      data: {
        version: 1,
        type: 'LOAD_PROJECT',
        payload: {
          projectVersion: '1.0',
          projectName: 'Fold test',
          units: 'mm',
          page: { width: 200, height: 150 },
          panels: [
            { id: 'fixed', vertices: [{ x: 0, y: 0 }, { x: 50, y: 0 }, { x: 50, y: 50 }, { x: 0, y: 50 }] },
            { id: 'folding', vertices: [{ x: 50, y: 0 }, { x: 100, y: 0 }, { x: 100, y: 50 }, { x: 50, y: 50 }] },
            { id: 'separate', vertices: [{ x: 110, y: 0 }, { x: 150, y: 0 }, { x: 150, y: 50 }, { x: 110, y: 50 }] },
          ],
          cutLines: [], creaseLines: [], hinges: [], mechanisms: [], constraints: [], artwork: [], materials: {},
        },
      },
    }))
  })
  await page.getByRole('button', { name: 'Switch to 3D' }).click()
  await page.getByLabel('Fixed panel').selectOption('fixed')
  await page.getByLabel('Folding panel').selectOption('separate')
  await expect(page.getByText('Panels must share exactly one complete edge.')).toBeVisible()
  await page.getByLabel('Folding panel').selectOption('folding')
  await page.getByLabel(/Fold angle/).fill('90')

  await expect.poll(() => page.evaluate(() => {
    const messages = (window as Window & { __editorMessages: { type: string; payload: Record<string, unknown> }[] }).__editorMessages
    return messages.filter((message) => message.type === 'SOLVE_SINGLE_HINGE').map((message) => message.payload)
  })).toHaveLength(2)
  const payloads = await page.evaluate(() => {
    const messages = (window as Window & { __editorMessages: { type: string; payload: Record<string, unknown> }[] }).__editorMessages
    return messages.filter((message) => message.type === 'SOLVE_SINGLE_HINGE').map((message) => message.payload)
  })
  expect(payloads[1]).toMatchObject({
    angleDegrees: 90,
    parentPanel: { id: 'fixed' },
    childPanel: { id: 'folding' },
    start: { x: 50, y: 0 },
    end: { x: 50, y: 50 },
  })

  await page.evaluate((requestId) => {
    window.dispatchEvent(new MessageEvent('desktop-message', {
      data: { version: 1, type: 'SINGLE_HINGE_FAILED', payload: { requestId, error: 'Old error' } },
    }))
  }, payloads[0].requestId)
  await expect(page.getByText('Old error')).toHaveCount(0)
  await page.evaluate((requestId) => {
    const identity = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]
    window.dispatchEvent(new MessageEvent('desktop-message', {
      data: {
        version: 1,
        type: 'SINGLE_HINGE_SOLVED',
        payload: { requestId, transforms: { fixed: identity, folding: identity } },
      },
    }))
  }, payloads[1].requestId)
  await expect(page.getByText('Preview only; the project is unchanged.')).toBeVisible()
  const updates = await page.evaluate(() => {
    const messages = (window as Window & { __editorMessages: { type: string }[] }).__editorMessages
    return messages.filter((message) => message.type === 'PROJECT_UPDATED').length
  })
  expect(updates).toBe(0)
})
