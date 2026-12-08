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
            lines = str(error).splitlines()
            reason = next((line.strip() for line in lines if "intercepts" in line or "not stable" in line or "not visible" in line or "not enabled" in line), "")
            check(f"click {text!r}", False, f"{lines[0]} {reason}")
    page.wait_for_timeout(400)


def dialog(page):
    return page.locator("[role=alertdialog]")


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
    page.wait_for_function("document.getElementById('loading')?.hidden === true", timeout=120_000)
    page.wait_for_timeout(1500)
    page.set_default_timeout(5000)
    page.screenshot(path=SHOTS / "01-inbox.png", full_page=True)
    text = body_text(page)
    check("inbox renders", "Everything your team still owes a customer." in text)
    check("seven open tickets", "7 tickets" in text)
    check("fonts load", page.evaluate("document.fonts.check('16px Inter') && document.fonts.check('16px Lucide', '\\ue0f7')"))
    tab_icons = page.evaluate("[...document.querySelectorAll('[role=tab] span[aria-hidden=true]')].length")
    check("tabs show icons", tab_icons == 4, f"{tab_icons} icons")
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
        check('step: Essentials: theme and connectivity', False, str(error).splitlines()[0])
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

        page.get_by_role("button", name="Back").first.click()
        page.wait_for_timeout(800)
        check("back returns to the inbox", "Everything your team still owes a customer." in body_text(page))

    except Exception as error:
        check('step: A ticket row is tappable and opens the ticket', False, str(error).splitlines()[0])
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
            dialog(page).get_by_role("button", name="Mia Okafor").click(timeout=5000)
            page.wait_for_timeout(600)
        check("assigning leaves selection mode", "tickets selected" not in body_text(page))

    except Exception as error:
        check('step: Bulk assignment with an action sheet', False, str(error).splitlines()[0])
        report_errors('Bulk assignment with an action sheet')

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
        check('step: New ticket: validation, then creation', False, str(error).splitlines()[0])
        report_errors('New ticket: validation, then creation')

    # Settings: dark theme reaches the page and the native controls.
    try:
        click_text(page, "Settings", role="tab")
        page.wait_for_timeout(600)
        try:
            page.locator("select").filter(has_text="Dark").first.select_option(label="Dark", timeout=5000)
        except Exception as error:
            check("choose the dark theme", False, str(error).splitlines()[0])
        page.wait_for_timeout(800)
        dark = scheme()
        background = page.evaluate("[...document.querySelectorAll('#ooui-body div')].map(d => getComputedStyle(d).backgroundColor).find(c => c === 'rgb(14, 19, 27)') || ''")
        check("dark theme applies", dark == "dark" and background != "", f"{dark} {background}")
        page.screenshot(path=SHOTS / "06-settings-dark.png", full_page=True)
        text = body_text(page)
        check("the device card names the browser", "This device" in text and "Browser" in text and "Chrome" in text and "Linux" in text,
              " | ".join(line for line in text.splitlines() if "Browser" in line or "Chrome" in line)[:200])

        # Preferences: saved settings survive a reload.
        click_text(page, "Save", role="button")
        page.wait_for_timeout(600)
        if dialog(page).count():
            dialog(page).get_by_role("button", name="OK").click(timeout=5000)
        page.reload()
        page.wait_for_function("document.getElementById('loading')?.hidden === true", timeout=120_000)
        page.wait_for_timeout(1500)
        check("the saved theme survives a reload", scheme() == "dark", scheme())

    except Exception as error:
        check('step: Settings: dark theme reaches the page and the native controls', False, str(error).splitlines()[0])
        report_errors('Settings: dark theme reaches the page and the native controls')

    # Narrow window.
    try:
        page.set_viewport_size({"width": 390, "height": 844})
        page.wait_for_timeout(800)
        for tab in ["Inbox", "New ticket", "Customers", "Settings"]:
            click_text(page, tab, role="tab")
            page.wait_for_timeout(500)
            check(f"no horizontal overflow on {tab} (narrow)", overflow(page) <= 0, f"{overflow(page)} px")
            page.screenshot(path=SHOTS / f"07-narrow-{tab.replace(' ', '-').lower()}.png", full_page=True)

    except Exception as error:
        check('step: Narrow window', False, str(error).splitlines()[0])
        report_errors('Narrow window')

    report_errors("the run")
    relevant = [error for error in errors if "favicon" not in error]
    check("no console errors", not relevant, f"{len(relevant)} errors")
    browser.close()

print(f"{len(failures)} failed: {failures}" if failures else "all browser checks passed")
sys.exit(1 if failures else 0)
