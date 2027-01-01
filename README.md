# Moza CSVBatch 1.0.0 — offline CSV merge, split and clean for Windows

**One-time price: USD 4.99 · perpetual license · no subscription**

Moza CSVBatch is a small native Windows desktop tool for one everyday job:
combining several CSV files and cleaning the result before it goes into a
spreadsheet, a database import, or a report.

- Merge multiple CSV files **by header name** (union of all columns, or first-file columns only). Missing cells stay empty.
- **Exact dedupe** by whole row, or by selected columns only. No fuzzy matching.
- Trim spaces in cells and remove empty rows.
- **Split** the result every N rows, with the header repeated in every part.
- Input delimiter auto-detection (comma, semicolon, tab, pipe). Output delimiter of your choice.
- UTF-8, UTF-8 BOM and Windows-1252 decoding. Text such as `00123` is kept exactly as text.
- Preview row counts and the first output rows **before** anything is saved.
- Original files are **never modified**. Outputs are written to a folder you choose, and existing files are never overwritten.

No account, no uploads, no ads, no subscription, no cloud sync. Your files stay on your device.

## Trial and license

The download is a fully working **trial**: every feature works, with a limit of
1,000 output rows per run. For larger jobs, a perpetual license removes the
limit. The license is USD 4.99 **one-time** — no subscription, no renewal.

To order a license, email **moozaa1319@gmail.com** with the subject
`Moza CSVBatch license`. You will receive a license key by email; paste it in
the app via **License… → Activate**. (Until the store purchase link is live,
licenses are issued manually by email — please allow a day for delivery.)

Not included, by design: XLSX/formula editing, fuzzy matching, saved cleaning
recipes, folder watching, and million-row streaming. CSVBatch loads files into
memory, so split very large inputs first.

## System requirements

- Windows 10 or Windows 11 (64-bit)
- .NET Framework 4.8 (already included with current Windows versions)

## Install

Run `MozaCSVBatch-Setup-1.0.0.exe`, or unzip the portable ZIP and run
`MozaCSVBatch.exe`. Two sample files are included in the `samples` folder, and
the app also has a **Load samples** button so you can try the merge in seconds.

## Privacy

See [PRIVACY.md](PRIVACY.md). In short: all processing is local; the app makes
no network connections.

## Support

moozaa1319@gmail.com — please include the app version (title bar) and a short
description of the problem. Do not send license keys or sensitive CSV content.

---

Copyright (c) 2027 Moza Creator. All rights reserved. See [LICENSE.txt](LICENSE.txt).
