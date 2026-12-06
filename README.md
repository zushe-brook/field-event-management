# Field Event Management System

Home assignment for a Level D software developer / team lead position.
The full requirements are in [docs/assignment.md](docs/assignment.md) (Hebrew), transcribed from the original [docs/assignment.docx](docs/assignment.docx).

Status: repository set up. No code yet.

## Required stack

.NET Core or Python, Angular, SQL Server (per the assignment). The backend choice is still open.

## How to run

To be written once the projects exist.

## Working preferences and decisions

This section records the decisions made in conversation with the AI assistant (Claude Code) while building the solution, with the reasoning behind each. The assignment asks to state which AI tools were used and what was checked, changed or rejected; this log is part of that answer.

| Date | Decision | Reasoning |
| --- | --- | --- |
| 2026-12-07 | Repository name: `field-event-management` | Descriptive English name that matches the system name in the assignment. |
| 2026-12-07 | Repository is **private** on GitHub | The assignment is the company's hiring test. Publishing it would expose the test and the solution to future candidates. Reviewers will be added as collaborators, or the repo will be made public at submission if asked. |
| 2026-12-07 | Keep the original .docx in `docs/` and add a Markdown transcription | The .docx is the source of truth; Markdown can be diffed, searched and linked to in git and read by tools. English filenames avoid Hebrew filename issues in git and terminals. |
| 2026-12-07 | Local folder `~/VibeCode/field-event-management` with its own git, ignored by the parent `VibeCode` repo | `VibeCode` is a separate repository for other work; the parent ignores this folder so the two histories stay apart. |
| 2026-12-07 | Documentation in English and Hebrew | Code and documentation in English as is standard; a Hebrew summary for the Hebrew-speaking reviewers. |
| 2026-12-07 | The assistant asks many questions along the way | So that every decision is made and understood by the candidate, as the assignment requires ("the AI suggested it" is not an accepted answer). |

## AI tools used

- Claude Code (Anthropic), used for repository setup so far. Details of what was checked, changed or rejected will be added as the work goes on.

---

## תקציר בעברית

מטלת בית למשרת מפתח תוכנה רמה ד: מערכת לניהול אירועי שטח בזמן אמת (Agent, שרת מרכזי, ממשק Angular, SQL Server). ההנחיות המלאות נמצאות ב-[docs/assignment.md](docs/assignment.md).

ההחלטות שהתקבלו בשיחה עם כלי ה-AI (Claude Code), כולל הנימוקים, מתועדות בטבלה "Working preferences and decisions" למעלה ויתעדכנו לאורך העבודה. עד כה: רפוזיטורי פרטי, שמירת קובץ ההנחיות המקורי לצד עותק Markdown, תיקייה מקומית עם git נפרד, ותיעוד בשתי השפות.
