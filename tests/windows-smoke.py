"""End-to-end Windows UI smoke test for Moza CSVBatch.

Launches the real app, clicks "Load samples", captures a window screenshot,
tries to switch dedupe to whole-row, clicks Process, dismisses the
"open folder" prompt with No, and verifies the saved CSV on disk.
Exits non-zero on any failure and prints control diagnostics.
"""
import os
import re
import sys
import time

from pywinauto import Application


def find_button(dlg, title):
    return dlg.child_window(title=title, control_type="Button")


def all_texts(dlg):
    texts = []
    for c in dlg.descendants():
        try:
            t = c.window_text()
        except Exception:
            continue
        if t:
            texts.append(t)
    return texts


def main():
    exe = os.path.abspath(sys.argv[1])
    shot = sys.argv[2] if len(sys.argv) > 2 else "app-screenshot.png"
    app = Application(backend="uia").start(exe)
    try:
        dlg = app.window(title_re=r"Moza CSVBatch.*")
        dlg.wait("visible", timeout=30)
        try:
            dlg.maximize()
        except Exception as e:
            print("maximize failed (continuing):", e)
        dlg.set_focus()
        time.sleep(1)

        find_button(dlg, "Load samples").click_input()
        time.sleep(1.5)

        # Generic output-folder text for the listing screenshot (no runner path).
        full_out = os.path.join(os.environ["USERPROFILE"], "Documents", "CSVBatch Output")
        for c in dlg.descendants(control_type="Edit"):
            try:
                if "CSVBatch Output" in (c.window_text() or ""):
                    c.set_edit_text("Documents\\CSVBatch Output")
                    print("output folder shown generic for screenshot")
                    break
            except Exception:
                continue
        time.sleep(0.5)

        # Screenshot of the populated window for editors / listing.
        os.makedirs(os.path.dirname(os.path.abspath(shot)), exist_ok=True)
        img = None
        try:
            img = dlg.capture_as_image()
        except Exception as e:
            print("capture_as_image failed, will fall back:", e)
        if img is None:
            from PIL import ImageGrab
            r = dlg.rectangle()
            img = ImageGrab.grab(bbox=(r.left, r.top, r.right, r.bottom))
        img.save(shot)
        print("screenshot saved:", shot)

        texts = all_texts(dlg)
        status = " ".join(texts)
        print("UI texts sample:", status[:600])
        if "Load samples" not in texts:
            raise AssertionError("Load samples button not found")

        # Best effort: switch dedupe combo to whole-row.
        dedupe_switched = False
        for combo in dlg.descendants(control_type="ComboBox"):
            try:
                combo.select("Whole identical rows")
                dedupe_switched = True
                print("dedupe combo switched to: Whole identical rows")
                break
            except Exception:
                continue
        time.sleep(1)
        texts = all_texts(dlg)
        joined = " ".join(texts)
        m = re.search(r"(\d+) rows after cleaning", joined)
        expected_rows = int(m.group(1)) if m else None
        print("expected output rows from status:", expected_rows, "dedupe_switched:", dedupe_switched)
        if expected_rows is None:
            raise AssertionError("status line with row count not found: " + joined[:500])

        for c in dlg.descendants(control_type="Edit"):
            try:
                if (c.window_text() or "") == "Documents\\CSVBatch Output":
                    c.set_edit_text(full_out)
                    print("output folder restored to:", full_out)
                    break
            except Exception:
                continue
        time.sleep(0.5)

        btn = find_button(dlg, "Process and save outputs")
        try:
            print("process button rect:", btn.rectangle(), "enabled:", btn.is_enabled())
        except Exception as e:
            print("process button info failed:", e)
        btn.click_input()
        print("process button clicked")
        time.sleep(2)

        # Dismiss the "Open the output folder now?" message box with No.
        # (Search the desktop: while the modal is up, the main-window spec
        # may not resolve through pywinauto.)
        dismissed = False
        try:
            from pywinauto import Desktop
            for _try in range(10):
                for w in Desktop(backend="uia").windows():
                    try:
                        if w.element_info.class_name == "#32770" and w.window_text() == "Moza CSVBatch":
                            print("found message box, UI texts:", " ".join(all_texts(w))[:300])
                            w.child_window(title="No", control_type="Button").click_input()
                            dismissed = True
                            break
                    except Exception:
                        continue
                if dismissed:
                    break
                time.sleep(1)
        except Exception as e:
            print("message-box dismissal failed:", e)
        print("message box dismissed:", dismissed)
        time.sleep(1)
        try:
            print("texts after process:", " ".join(all_texts(dlg))[:800])
        except Exception as e:
            print("main window texts unavailable:", e)

        out_dir = os.path.join(os.environ["USERPROFILE"], "Documents", "CSVBatch Output")
        out_file = os.path.join(out_dir, "csvbatch-output.csv")
        # The app never overwrites: accept the newest csvbatch-output*.csv.
        candidates = []
        for _try in range(5):
            if os.path.isdir(out_dir):
                candidates = [os.path.join(out_dir, f) for f in os.listdir(out_dir) if f.startswith("csvbatch-output")]
            if candidates:
                break
            time.sleep(1)
        if not candidates:
            raise AssertionError(f"no output file in {out_dir}")
        out_file = max(candidates, key=os.path.getmtime)
        with open(out_file, encoding="utf-8-sig") as fh:
            content = fh.read()
        lines = [ln for ln in content.replace("\r\n", "\n").split("\n") if ln != ""]
        print("output file:", out_file)
        print("output lines (incl header):", len(lines))
        print(content[:500])
        header = lines[0]
        assert header == "id,name,code,qty,extra", f"unexpected header: {header}"
        data_rows = len(lines) - 1
        assert data_rows == expected_rows, f"data rows {data_rows} != status {expected_rows}"
        assert '00123,"Widget, large",A-1' in content, "leading zero / quoted comma cell missing"
        if dedupe_switched:
            assert content.count("00123") == 1, "exact duplicate row should be removed after trim+dedupe"
        print("WINDOWS UI SMOKE TEST PASSED")
    except Exception:
        try:
            dlg.print_control_identifiers()
        except Exception:
            pass
        raise
    finally:
        try:
            app.kill()
        except Exception:
            pass


if __name__ == "__main__":
    main()
