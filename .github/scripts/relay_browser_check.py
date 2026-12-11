"""Drives the published Relay sample in Chromium and checks what a person would see and do.

Run after publishing Relay to a folder and serving it, for example:
    python -m http.server 8123 --directory site/relay &
    python .github/scripts/relay_browser_check.py http://localhost:8123/ screenshots
Every check prints one line; the script exits with 1 when one fails. Screenshots go to the given folder.
"""
import json
import sys
from pathlib import Path

from playwright.sync_api import sync_playwright

URL = sys.argv[1] if len(sys.argv) > 1 else "http://localhost:8123/"
SHOTS = Path(sys.argv[2] if len(sys.argv) > 2 else "screenshots")
SHOTS.mkdir(parents=True, exist_ok=True)
failures = []


def check(name, condition, detail=""):
    print(("PASS " if condition else "FAIL ") + name + (f" — {detail}" if detail else ""), flush=True)
    if not condition:
        failures.append(name)


def body_text(page):
    return page.evaluate("document.getElementById('ooui-body').innerText")


def overflow(page):
    return page.evaluate("document.documentElement.scrollWidth - innerWidth")


def click_text(page, text, role=None, exact=True):
    locator = page.get_by_role(role, name=text, exact=exact) if role else page.get_by_text(text, exact=exact)
    try:
        locator.first.click(timeout=5000)
    except Exception:
        # One retry: a page that is still settling (a reload, a resize) can keep an element moving for a moment.
        page.wait_for_timeout(1000)
        try:
            locator.first.click(timeout=5000)
        except Exception as error:  # report and go on, so one broken step does not hide the others
            check(f"click {text!r}", False, why(error))
            page.screenshot(path=SHOTS / f"failed-click-{text.replace(' ', '-').lower()}.png")
    page.wait_for_timeout(400)


def why(error):
    """The first line of a Playwright error and the last lines of its call log, which say what got in the way."""
    lines = [line.strip() for line in str(error).splitlines() if line.strip()]
    return " / ".join(lines[:1] + lines[-4:])


def flyout_contrast(page, theme):
    """Unselected flyout entries must read on the flyout's own background (they once took the page's text color)."""
    entry_colors = page.evaluate("""[...document.querySelectorAll('.ooui-shell-flyout-item:not([data-checked=true])')].map(e => {
        const c = getComputedStyle(e).color.match(/\\d+/g).map(Number);
        const b = getComputedStyle(document.querySelector('.ooui-shell-flyout')).backgroundColor.match(/\\d+/g).map(Number);
        return Math.abs((c[0] + c[1] + c[2]) - (b[0] + b[1] + b[2])) / 3; })""")
    check(f"flyout entries read on the flyout ({theme})", entry_colors and min(entry_colors) > 120, str([round(c) for c in entry_colors]))


def dialog(page):
    return page.locator("[role=alertdialog]")


def wait_loaded(page):
    page.wait_for_function("document.getElementById('loading')?.hidden === true", timeout=120_000)
    page.wait_for_timeout(1500)


def open_flyout_entry(page, title):
    """Shell's flyout: a sidebar in a wide window, a drawer behind the menu button in a narrow one."""
    menu = page.locator(".ooui-shell-menu")
    if menu.count() and menu.first.is_visible():
        menu.first.click()
        page.wait_for_timeout(500)
    page.locator(".ooui-shell-flyout-item").filter(has_text=title).first.click(timeout=5000)
    page.wait_for_timeout(700)


with sync_playwright() as playwright:
    browser = playwright.chromium.launch()
    # Clipboard permissions, so the check can read back what Relay copied.
    context = browser.new_context(viewport={"width": 1280, "height": 900}, permissions=["clipboard-read", "clipboard-write"])
    page = context.new_page()
    errors = []
    page.on("console", lambda message: errors.append(message.text) if message.type == "error" else None)
    page.on("pageerror", lambda error: errors.append(str(error)))

    reported = [0]

    def report_errors(step):
        # .NET writes an exception one line per console message, so print every new line, not just the last few.
        relevant = [error for error in errors[reported[0]:] if "favicon" not in error]
        reported[0] = len(errors)
        if relevant:
            print(f"console errors after {step}:", flush=True)
            for error in relevant[:120]:
                print("  " + error[:400], flush=True)

    page.goto(URL)
    wait_loaded(page)
    page.set_default_timeout(5000)
    page.screenshot(path=SHOTS / "01-inbox.png", full_page=True)
    text = body_text(page)
    check("inbox renders", "Everything your team still owes a customer." in text)
    check("seven open tickets", "7 tickets" in text)
    check("fonts load", page.evaluate("document.fonts.check('16px Inter') && document.fonts.check('16px Lucide', '\\ue0f7')"))
    tab_icons = page.evaluate("[...document.querySelectorAll('[role=tab] span[aria-hidden=true]')].length")
    check("tabs show icons", tab_icons == 3, f"{tab_icons} icons")
    flyout_entries = page.evaluate("[...document.querySelectorAll('.ooui-shell-flyout-item')].map(e => e.innerText.trim())")
    check("the flyout lists the destinations", all(any(title in entry for entry in flyout_entries) for title in ["Inbox", "New ticket", "Customers", "Reports", "Settings"]), str(flyout_entries))
    flyout_contrast(page, "light")
    check("a wide window shows the flyout as a sidebar", page.locator(".ooui-shell-flyout").first.is_visible() and not page.locator(".ooui-shell-menu").first.is_visible())
    check("no horizontal overflow (desktop)", overflow(page) <= 0, f"{overflow(page)} px")

    def scheme():
        return page.evaluate("getComputedStyle(document.querySelector('#ooui-body > div')).colorScheme")

    # Essentials: AppInfo follows the browser's light or dark setting, Connectivity its network state.
    try:
        page.emulate_media(color_scheme="dark")
        page.wait_for_timeout(800)
        check("the System theme follows the browser", scheme() == "dark", scheme())
        page.emulate_media(color_scheme="light")
        page.wait_for_timeout(800)
        check("and switches back", scheme() == "light", scheme())
        context.set_offline(True)
        page.wait_for_timeout(800)
        check("going offline shows the banner", "You are offline" in body_text(page))
        page.screenshot(path=SHOTS / "01b-offline.png")
        context.set_offline(False)
        page.wait_for_timeout(800)
        check("coming back hides it", "You are offline" not in body_text(page))
    except Exception as error:
        check('step: Essentials: theme and connectivity', False, why(error))
        page.screenshot(path=SHOTS / 'failed-step.png')
        if dialog(page).count():
            page.keyboard.press('Escape')
        report_errors('Essentials: theme and connectivity')

    # A ticket row is tappable and opens the ticket.
    try:
        row = page.get_by_role("button", name="Invoice shows the wrong VAT number", exact=False)
        check("ticket rows are buttons", row.count() >= 1)
        row.first.click()
        page.wait_for_timeout(800)
        text = body_text(page)
        check("tapping a row opens the ticket", "Conversation" in text and "#1042" in text)
        page.screenshot(path=SHOTS / "02-ticket.png", full_page=True)

        click_text(page, "Copy ticket", role="button")
        page.wait_for_timeout(500)
        copied = page.evaluate("navigator.clipboard.readText()")
        check("copy puts the ticket on the clipboard", copied.startswith("#1042 Invoice shows the wrong VAT number"), copied)
        check("and says so", "Copied #1042 to the clipboard." in body_text(page))

        page.locator("textarea").first.fill("Thanks, a corrected invoice is on its way.")
        page.wait_for_timeout(300)
        click_text(page, "Send reply", role="button")
        page.wait_for_timeout(1500)
        check("a reply is sent", "a corrected invoice is on its way" in body_text(page))

        click_text(page, "Delete", role="button")
        check("delete asks first", dialog(page).count() == 1)
        page.screenshot(path=SHOTS / "03-confirm.png")
        page.keyboard.press("Escape")
        page.wait_for_timeout(400)
        check("escape closes the dialog", dialog(page).count() == 0)

        # Shell routes are the address: a reload (or a bookmark) opens the same ticket again.
        address = page.evaluate("location.hash")
        check("the address names the ticket", "ticket?number=1042" in address, address)
        page.reload()
        wait_loaded(page)
        text = body_text(page)
        check("a reload opens the same ticket", "Conversation" in text and "#1042" in text, text[:200].replace("\n", " | "))

        page.get_by_role("button", name="Back").first.click()
        page.wait_for_timeout(800)
        check("back returns to the inbox", "Everything your team still owes a customer." in body_text(page))

    except Exception as error:
        check('step: A ticket row is tappable and opens the ticket', False, why(error))
        page.screenshot(path=SHOTS / 'failed-step.png')
        if dialog(page).count():
            page.keyboard.press('Escape')
        report_errors('A ticket row is tappable and opens the ticket')

    # Bulk assignment with an action sheet.
    try:
        click_text(page, "Select", role="button")
        page.get_by_role("button", name="Webhook retries flood our endpoint", exact=False).first.click()
        page.get_by_role("button", name="How do I invite external reviewers?", exact=False).first.click()
        page.wait_for_timeout(500)
        check("two tickets selected", "2 tickets selected" in body_text(page), body_text(page)[:300].replace("\n", " | "))
        report_errors("selecting")
        click_text(page, "Assign", role="button")
        check("assign shows an action sheet", dialog(page).count() == 1)
        page.screenshot(path=SHOTS / "04-assign.png")
        if dialog(page).count():
            sheet = dialog(page).get_by_role("button", name="Mia Okafor")
            check("the sheet offers Mia Okafor", sheet.count() == 1, str(dialog(page).inner_text()).replace("\n", " | "))
            sheet.click(timeout=5000)
            page.wait_for_timeout(600)
        check("assigning leaves selection mode", "tickets selected" not in body_text(page))

    except Exception as error:
        check('step: Bulk assignment with an action sheet', False, why(error))
        page.screenshot(path=SHOTS / 'failed-step.png')
        if dialog(page).count():
            page.keyboard.press('Escape')
        report_errors('Bulk assignment with an action sheet')

    # SwipeView: drag a row to the left with the mouse, then resolve the ticket.
    try:
        subject = "How do I invite external reviewers?"
        row = page.get_by_role("button", name=subject, exact=False).first
        box = row.bounding_box()
        y = box["y"] + box["height"] / 2
        page.mouse.move(box["x"] + box["width"] - 40, y)
        page.mouse.down()
        for step in range(1, 13):
            page.mouse.move(box["x"] + box["width"] - 40 - step * 20, y)
            page.wait_for_timeout(16)
        page.mouse.up()
        page.wait_for_timeout(600)
        page.screenshot(path=SHOTS / "04b-swipe.png")
        resolve = page.get_by_role("button", name="Resolve", exact=True)
        check("a swipe reveals the actions", resolve.count() >= 1 and resolve.first.is_visible())
        check("and does not open the ticket", "Everything your team still owes a customer." in body_text(page))
        resolve.first.click(timeout=5000)
        page.wait_for_timeout(800)
        check("resolving takes the ticket out of the open list", subject not in body_text(page))
    except Exception as error:
        check('step: SwipeView: drag a row to the left with the mouse, then resolve the ticket', False, why(error))
        page.screenshot(path=SHOTS / 'failed-step.png')
        if dialog(page).count():
            page.keyboard.press('Escape')
        report_errors('SwipeView')

    # Context menu (FlyoutBase.ContextFlyout): a right click on a row shows its actions instead of the browser's menu.
    try:
        subject = "Dark mode for the customer portal"
        page.get_by_role("button", name=subject, exact=False).first.click(button="right")
        page.wait_for_timeout(500)
        menu = page.locator(".ooui-menu").first
        check("a right click opens the row's menu", menu.is_visible())
        items = [text.strip() for text in page.locator(".ooui-menu-item").all_inner_texts()]
        check("with the row's actions", items == ["Open", "Take", "Resolve"], str(items))
        page.screenshot(path=SHOTS / "04c-context-menu.png")
        page.keyboard.press("Escape")
        page.wait_for_timeout(300)
        check("escape closes the menu", page.locator(".ooui-menu").count() == 0)
        page.get_by_role("button", name=subject, exact=False).first.click(button="right")
        page.wait_for_timeout(400)
        page.locator(".ooui-menu-item").filter(has_text="Resolve").first.click()
        page.wait_for_timeout(800)
        check("an action from the menu resolves the ticket", subject not in body_text(page))
    except Exception as error:
        check('step: context menu', False, why(error))
        page.screenshot(path=SHOTS / 'failed-step.png')
        page.keyboard.press('Escape')
        report_errors('context menu')

    # Menu bar (the page's MenuBarItems) with keyboard shortcuts, and a modal page (About Relay) with shapes,
    # formatted text, a TableView, a WebView and a HybridWebView.
    try:
        bar = page.locator(".ooui-menubar")
        check("the inbox has a menu bar", bar.count() == 1 and bar.first.is_visible())
        bar.get_by_role("menuitem", name="View").click()
        page.wait_for_timeout(400)
        page.locator(".ooui-menu-item").filter(has_text="Unassigned").first.click()
        page.wait_for_timeout(800)
        text = body_text(page)
        check("View > Unassigned filters the inbox", "Invoice shows the wrong VAT number" in text and "Export to CSV drops accented names" not in text)
        bar.get_by_role("menuitem", name="View").click()
        page.wait_for_timeout(400)
        page.locator(".ooui-menu-item").filter(has_text="All tickets").first.click()
        page.wait_for_timeout(800)
        check("View > All tickets shows them all again", "Export to CSV drops accented names" in body_text(page))

        page.evaluate("document.activeElement && document.activeElement.blur()")
        page.keyboard.press("F1")
        page.wait_for_timeout(1500)
        modal = page.locator(".ooui-modal")
        check("F1 opens About Relay as a modal page", modal.count() == 1 and modal.first.get_attribute("aria-label") == "About Relay")
        page.wait_for_timeout(1500)
        page.screenshot(path=SHOTS / "08-about.png", full_page=True)
        shapes = page.evaluate("""[...document.querySelectorAll('.ooui-modal canvas.ooui-shape-canvas')].map(c => {
            const d = c.getContext('2d').getImageData(0, 0, c.width, c.height).data;
            let n = 0; for (let i = 3; i < d.length; i += 4) if (d[i]) n++; return n; })""")
        check("the logo's shapes are drawn", len(shapes) == 2 and all(count > 100 for count in shapes), str(shapes))
        about = modal.first.inner_text()
        # The table's section titles are set in capitals by CSS, which innerText reflects.
        check("formatted text and the table view", "shown in the browser by Ooui" in about and "this copy of relay" in about.lower() and "shortcuts" in about.lower(),
              about[:300].replace("\n", " | "))
        notes = page.frame_locator("iframe.ooui-webview")
        check("the web view shows the release notes", "Relay 2.1" in notes.locator("h3").inner_text(timeout=5000))
        notes.locator("#more").click()
        check("and its own script runs", notes.locator("#details").is_visible())
        status = page.frame_locator("iframe.ooui-hybridwebview")
        status.locator("#status").filter(has_text="open tickets").wait_for(timeout=8000)
        check("the hybrid page asks the app (InvokeDotNet)", "open tickets" in status.locator("#status").inner_text())
        status.locator("#ping").click()
        status.locator("#reply").filter(has_text="pong").wait_for(timeout=8000)
        check("and the app answers its raw message", "pong:" in status.locator("#reply").inner_text())
        check("the page underneath is inert", page.evaluate("!!document.querySelector('.ooui-modal').parentElement.querySelector(':scope > [inert]')"))
        modal.first.focus()
        page.keyboard.press("Escape")
        page.wait_for_timeout(800)
        check("escape closes the modal page", page.locator(".ooui-modal").count() == 0)
    except Exception as error:
        check('step: menu bar and modal page', False, why(error))
        page.screenshot(path=SHOTS / 'failed-step.png')
        # Leave the modal page, so the next steps work on the app.
        if page.locator(".ooui-modal").count():
            page.locator(".ooui-modal").get_by_role("button", name="Close").first.click()
            page.wait_for_timeout(600)
        report_errors('menu bar and modal page')

    # Reports: GraphicsView charts and a CarouselView with an IndicatorView, reached through the flyout.
    try:
        open_flyout_entry(page, "Reports")
        page.wait_for_timeout(800)
        check("the flyout opens Reports", "How the desk is doing right now." in body_text(page))
        check("Reports has a short address", page.evaluate("location.hash") == "#//reports", page.evaluate("location.hash"))
        painted = page.evaluate("""[...document.querySelectorAll('canvas.ooui-graphics')].map(c => {
            const d = c.getContext('2d').getImageData(0, 0, c.width, c.height).data;
            let n = 0; for (let i = 3; i < d.length; i += 4) if (d[i]) n++; return n; })""")
        check("both charts are drawn", len(painted) == 2 and all(count > 500 for count in painted), str(painted))
        page.screenshot(path=SHOTS / "05r-reports.png", full_page=True)
        chart = page.locator("canvas.ooui-graphics").first
        box = chart.bounding_box()
        page.mouse.click(box["x"] + 200, box["y"] + 12)
        page.wait_for_timeout(600)
        check("tapping a bar shows its number", "ticket" in page.get_by_label("Selected bar").first.inner_text(), page.get_by_label("Selected bar").first.inner_text())
        dots = page.get_by_role("tab", name="Slide", exact=False)
        check("the indicator has a dot per card", dots.count() >= 2, f"{dots.count()} dots")
        dots.nth(1).click()
        page.wait_for_timeout(900)
        scrolled = page.evaluate("Math.max(...[...document.querySelectorAll('[class^=ooui-carousel]')].map(e => e.scrollLeft))")
        check("a dot moves the carousel", scrolled > 0 and dots.nth(1).get_attribute("aria-selected") == "true", f"scrollLeft {scrolled}")
        page.screenshot(path=SHOTS / "05s-carousel.png", full_page=True)

        # Drag and drop: the last unassigned ticket onto Noah's card.
        chip = page.get_by_label("Invoice shows the wrong VAT number")
        noah = page.get_by_label("Noah Becker")
        check("the workload board shows the unassigned ticket", chip.count() == 1 and "1 open ticket" in noah.inner_text())
        chip.drag_to(noah)
        page.wait_for_timeout(1000)
        check("dropping it on an agent assigns it", page.get_by_label("Invoice shows the wrong VAT number").count() == 0
              and "2 open tickets" in page.get_by_label("Noah Becker").inner_text(), page.get_by_label("Noah Becker").inner_text())
        page.screenshot(path=SHOTS / "05t-workload.png", full_page=True)
        open_flyout_entry(page, "Inbox")
    except Exception as error:
        check('step: Reports: charts and carousel', False, why(error))
        page.screenshot(path=SHOTS / 'failed-step.png')
        if dialog(page).count():
            page.keyboard.press('Escape')
        open_flyout_entry(page, "Inbox")
        report_errors('Reports')

    # New ticket: validation, then creation.
    try:
        click_text(page, "New ticket", role="tab")
        page.wait_for_timeout(600)
        click_text(page, "Create ticket", role="button")
        text = body_text(page)
        check("errors appear after submit", "Give the ticket a subject." in text and "Choose the customer this ticket is for." in text)
        page.screenshot(path=SHOTS / "05-new-errors.png", full_page=True)
        page.get_by_placeholder("Short summary", exact=False).fill("Printer queue stuck since the update")
        try:
            page.locator("select").filter(has_text="Wingtip Cycles").first.select_option(label="Wingtip Cycles", timeout=5000)
        except Exception as error:
            check("choose a customer", False, str(error).splitlines()[0])
        page.get_by_placeholder("What happened", exact=False).fill("Jobs stay in the queue since this morning.")
        page.wait_for_timeout(500)
        # FilePicker: the browser's file dialog, answered by Playwright.
        try:
            with page.expect_file_chooser(timeout=5000) as chooser:
                page.get_by_role("button", name="Attach a file").click()
            chooser.value.set_files(files=[{"name": "queue-log.txt", "mimeType": "text/plain", "buffer": b"12:01 job 4711 waiting\n" * 64}])
            page.wait_for_timeout(1000)
            check("the picked file is listed", "queue-log.txt" in body_text(page) and "1.4 KB" in body_text(page))
            page.screenshot(path=SHOTS / "05b-attachment.png", full_page=True)
        except Exception as error:
            check("pick a file", False, str(error).splitlines()[0])
        check("customer fills the contact email", page.get_by_placeholder("name@company.com").input_value() == "lucas@wingtip.example")
        click_text(page, "Create ticket", role="button")
        page.wait_for_timeout(600)
        check("creation is confirmed", dialog(page).count() == 1 and "Ticket created" in dialog(page).inner_text())
        if dialog(page).count():
            dialog(page).get_by_role("button", name="OK").click(timeout=5000)
            page.wait_for_timeout(800)
        check("the inbox shows the new ticket", "Printer queue stuck since the update" in body_text(page))
        page.get_by_role("button", name="Printer queue stuck since the update", exact=False).first.click()
        page.wait_for_timeout(800)
        check("the new ticket keeps its attachment", "Attachments" in body_text(page) and "queue-log.txt" in body_text(page))
        page.get_by_role("button", name="Back").first.click()
        page.wait_for_timeout(600)

    except Exception as error:
        check('step: New ticket: validation, then creation', False, why(error))
        page.screenshot(path=SHOTS / 'failed-step.png')
        if dialog(page).count():
            page.keyboard.press('Escape')
        report_errors('New ticket: validation, then creation')

    # Settings: dark theme reaches the page and the native controls.
    try:
        open_flyout_entry(page, "Settings")
        check("Settings has a short address", page.evaluate("location.hash") == "#//settings", page.evaluate("location.hash"))
        try:
            page.locator("select").filter(has_text="Dark").first.select_option(label="Dark", timeout=5000)
        except Exception as error:
            check("choose the dark theme", False, str(error).splitlines()[0])
        page.wait_for_timeout(800)
        dark = scheme()
        background = page.evaluate("[...document.querySelectorAll('#ooui-body div')].map(d => getComputedStyle(d).backgroundColor).find(c => c === 'rgb(14, 19, 27)') || ''")
        check("dark theme applies", dark == "dark" and background != "", f"{dark} {background}")
        page.screenshot(path=SHOTS / "06-settings-dark.png", full_page=True)
        flyout_contrast(page, "dark")
        text = body_text(page)
        check("the device card names the browser", "This device" in text and "Browser" in text and "Chrome" in text and "Linux" in text,
              " | ".join(line for line in text.splitlines() if "Browser" in line or "Chrome" in line)[:200])

        # Preferences: saved settings survive a reload.
        click_text(page, "Save", role="button")
        page.wait_for_timeout(600)
        if dialog(page).count():
            dialog(page).get_by_role("button", name="OK").click(timeout=5000)
        page.reload()
        wait_loaded(page)
        check("the saved theme survives a reload", scheme() == "dark", scheme())

    except Exception as error:
        check('step: Settings: dark theme reaches the page and the native controls', False, why(error))
        page.screenshot(path=SHOTS / 'failed-step.png')
        if dialog(page).count():
            page.keyboard.press('Escape')
        report_errors('Settings: dark theme reaches the page and the native controls')

    # Narrow window.
    try:
        page.set_viewport_size({"width": 390, "height": 844})
        page.wait_for_timeout(800)
        check("a narrow window hides the flyout behind the menu button",
              page.locator(".ooui-shell-menu").first.is_visible() and not page.locator(".ooui-shell-flyout").first.is_visible())
        open_flyout_entry(page, "Inbox")
        for tab in ["Inbox", "New ticket", "Customers"]:
            click_text(page, tab, role="tab")
            page.wait_for_timeout(500)
            check(f"no horizontal overflow on {tab} (narrow)", overflow(page) <= 0, f"{overflow(page)} px")
            page.screenshot(path=SHOTS / f"07-narrow-{tab.replace(' ', '-').lower()}.png", full_page=True)
        page.locator(".ooui-shell-menu").first.click()
        page.wait_for_timeout(500)
        check("the menu button opens the drawer", page.locator(".ooui-shell-flyout").first.is_visible())
        page.screenshot(path=SHOTS / "07-narrow-drawer.png")
        page.keyboard.press("Escape")
        page.wait_for_timeout(500)
        check("escape closes it", not page.locator(".ooui-shell-flyout").first.is_visible())
        for entry in ["Reports", "Settings"]:
            open_flyout_entry(page, entry)
            check(f"the drawer opens {entry} and closes", not page.locator(".ooui-shell-flyout").first.is_visible())
            check(f"no horizontal overflow on {entry} (narrow)", overflow(page) <= 0, f"{overflow(page)} px")
            page.screenshot(path=SHOTS / f"07-narrow-{entry.lower()}.png", full_page=True)

    except Exception as error:
        check('step: Narrow window', False, why(error))
        page.screenshot(path=SHOTS / 'failed-step.png')
        if dialog(page).count():
            page.keyboard.press('Escape')
        report_errors('Narrow window')

    report_errors("the run")
    relevant = [error for error in errors if "favicon" not in error]
    check("no console errors", not relevant, f"{len(relevant)} errors")
    browser.close()

print(f"{len(failures)} failed: {failures}" if failures else "all browser checks passed")
sys.exit(1 if failures else 0)
