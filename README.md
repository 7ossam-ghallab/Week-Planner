# WeekPlanner

A local-first weekly planner for Windows: plan your time in blocks, get real alarms for timers and reminders, keep notes, and see where your time goes — in English (LTR) or Arabic (RTL).

![Week view](screenshots/week.png)

## Screenshots

Dummy data, Space theme.

| | |
|---|---|
| ![Month view](screenshots/month.png) | ![Statistics](screenshots/stats.png) |
| Month view | Statistics page |
| ![Notes](screenshots/notes.png) | ![Timers and reminders](screenshots/timers.png) |
| Notes | Timers & reminders |
| ![Top island](screenshots/island.png) | |
| Dynamic Island (hover the top-edge handle) | |

## Tech stack

- **C# / .NET 8 + WPF** desktop shell (tray, windows, Dynamic Island)
- **WebView2** host with a dependency-free HTML/CSS/vanilla-JS frontend
- **SQLite via EF Core 8** — all data stays local in `%APPDATA%\WeekPlanner` (`data.db`, `settings.json`)
- Native looping alarm sounds (generated WAV), Windows notifications

## Features

- **Planning** — week / month / year views, nameable color-coded time blocks with subcategories and notes; blocks switch to **In progress** when their time starts, and when the time is up a prompt lets you extend the time, keep it as done, or cancel it. Hold **Shift** and drag a block to drop a copy at another time or day
- **Dynamic Island** — the island's empty **Now** section offers **Start now** (opens a full-screen blurred creation popup that adds an open-ended block, which keeps expanding with the clock until finished; the next scheduled block automatically closes it and takes over as **In progress**) and **Add later** (schedules a regular block for later), plus timer, reminder, fast-reminder and note buttons
- **Timers & reminders** — full-screen alarm windows with looping sound, snooze and stop; edit any timer/reminder name and time; quick controls from the top Dynamic Island (hover handle, swipe up for a quick note)
- **Notes** — rich-text editor plus Markdown formatting (`#` headings, `*italic*` / `_italic_`, `**bold**`, `~~strike~~`, lists, quotes and links) that renders consistently in note cards, dialogs, block notes and the native reader window; search, pinning, simple color-coded cards with a per-note color picker (also in the island quick note) and a five-line formatted preview on the Notes page; chosen colors carry into the top island, where longer notes show an open-in-new-window icon; both the Notes page **Show All** button and the island open the full note in its own color-styled reader window with a custom scrollbar and quick inline editing
- **Statistics** — weekly/monthly/custom ranges, interactive charts, completion breakdowns, plus per-day totals in the calendar
- **Appearance** — Dark, Light, and Space (black sky with drifting stars and shooting stars) themes; accent colors, corner roundness, 12/24-hour clock; full Arabic RTL and English LTR layouts

## Build & run

```powershell
dotnet build
dotnet run
```

Backup, export, and import live in **Settings → Data**.
