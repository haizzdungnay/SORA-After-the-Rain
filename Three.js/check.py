"""Run after npm ci with Python Playwright and Chrome installed."""
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from statistics import mean
from threading import Thread

from playwright.sync_api import sync_playwright


class LocalFiles(SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=Path(__file__).resolve().parent, **kwargs)

    def log_message(self, *args):
        pass


def sample(page):
    # Read in the same animation frame as the draw. A screenshot taken after
    # the browser swaps buffers can't use WebGL's default drawing buffer.
    return page.evaluate("""() => new Promise(resolve => requestAnimationFrame(() => {
        const gl = document.querySelector('canvas').getContext('webgl2')
        const w = gl.drawingBufferWidth, h = gl.drawingBufferHeight
        const pixels = new Uint8Array(w*h*4), samples = []
        gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,pixels)
        for(let i=0;i<pixels.length;i+=4*157) samples.push(pixels[i+1])
        resolve(gl.getError() === gl.NO_ERROR ? samples : [])
    }))""")


def difference(a, b):
    return mean(abs(x-y) for x,y in zip(a,b))


with ThreadingHTTPServer(('127.0.0.1', 0), LocalFiles) as server, sync_playwright() as pw:
    Thread(target=server.serve_forever, daemon=True).start()
    browser = pw.chromium.launch(channel='chrome', args=['--enable-gpu'])
    page = browser.new_page(viewport={'width': 960, 'height': 600})
    errors = []
    page.on('pageerror', lambda exc: errors.append(str(exc)))
    page.on('console', lambda msg: errors.append(msg.text) if msg.type == 'error' else None)
    page.goto(f'http://127.0.0.1:{server.server_port}/', timeout=60000)
    assert page.locator('body.ready').count(), (page.locator('#status').text_content(), errors)
    start = sample(page)
    assert start and 25 < mean(start) < 200 and max(start) > 210, errors
    page.keyboard.down('w')
    page.wait_for_timeout(1300)
    page.keyboard.up('w')
    page.wait_for_timeout(350)
    moved = sample(page)
    assert moved and difference(start, moved) > 12, 'Walk did not change the view'
    page.mouse.move(420, 310)
    page.mouse.down()
    page.mouse.move(760, 270, steps=5)
    page.mouse.up()
    turned = sample(page)
    assert turned and difference(moved, turned) > 12, 'Look did not change the view'
    page.keyboard.press('r')
    page.wait_for_timeout(900)
    reset = sample(page)
    assert reset and difference(start, reset) < 9, 'Reset did not restore the initial view'
    assert not errors, errors
    browser.close()
    server.shutdown()
    print('PASS Chrome WebGL2 render, walk, look and reset')
