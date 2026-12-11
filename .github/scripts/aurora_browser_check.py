"""Opens the published Aurora sample under a sub-path, as GitHub Pages serves it, and checks that it renders.

Run after publishing Aurora to site/aurora and serving site/, for example:
    python -m http.server 8124 --directory site &
    python .github/scripts/aurora_browser_check.py http://localhost:8124/aurora/ screenshots
Every check prints one line; the script exits with 1 when one fails.
"""
import sys
from pathlib import Path

from playwright.sync_api import sync_playwright

URL = sys.argv[1] if len(sys.argv) > 1 else "http://localhost:8124/aurora/"
SHOTS = Path(sys.argv[2] if len(sys.argv) > 2 else "screenshots")
SHOTS.mkdir(parents=True, exist_ok=True)
failures = []


def check(name, condition, detail=""):
    print(("PASS " if condition else "FAIL ") + name + (f" — {detail}" if detail else ""), flush=True)
    if not condition:
        failures.append(name)


def broken_images(page):
    """Images that finished loading without pixels: a wrong URL."""
    return page.evaluate("""[...document.querySelectorAll('#ooui-body img')]
        .filter(img => img.complete && img.naturalWidth === 0).map(img => img.src)""")


with sync_playwright() as playwright:
    browser = playwright.chromium.launch()
    page = browser.new_page(viewport={"width": 1280, "height": 900})
    errors = []
    page.on("console", lambda message: errors.append(message.text) if message.type == "error" else None)
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.goto(URL)
    page.wait_for_function("document.getElementById('loading')?.hidden === true", timeout=120_000)
    page.wait_for_timeout(2500)
    page.screenshot(path=SHOTS / "aurora-01-explore.png", full_page=True)

    hero = page.locator("[data-automation-id='hero-image'] img, img[data-automation-id='hero-image']").first
    source = hero.get_attribute("src") if hero.count() else None
    check("the hero image is a file name the browser resolves", source == "images/lofoten.webp", str(source))
    hero.evaluate("img => img.decode().catch(() => {})")
    check("and loads under the sub-path", hero.evaluate("img => img.naturalWidth") > 0,
          hero.evaluate("img => img.currentSrc"))
    cards = page.locator("[data-automation-id='destination-card']")
    check("destination cards render from the item template", cards.count() > 0, str(cards.count()))
    page.wait_for_timeout(1500)
    check("no image is broken", broken_images(page) == [], str(broken_images(page)))

    page.locator("[data-automation-id='open-destination']").first.click()
    page.wait_for_timeout(1500)
    title = page.locator("[data-automation-id='destination-title']")
    check("Discover opens the destination", title.count() > 0 and title.first.inner_text().strip() != "",
          title.first.inner_text() if title.count() else "")
    page.wait_for_timeout(1000)
    check("its images load too", broken_images(page) == [], str(broken_images(page)))
    page.screenshot(path=SHOTS / "aurora-02-destination.png", full_page=True)

    check("no errors in the console", errors == [], " | ".join(errors)[:400])
    browser.close()

print(f"{len(failures)} failed: {failures}" if failures else "all Aurora checks passed")
sys.exit(1 if failures else 0)
