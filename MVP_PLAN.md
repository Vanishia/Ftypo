# Ftypo MVP Plan

详见mvp_roadmap.md

## 1. Objective

Ftypo is a local Windows desktop app for English spelling drills. The MVP goal is to make one-person daily use stable enough: import a word list, practice due words, recover from interruption, and keep data local.

## 2. Target User

- A single self-study user on Windows
- Comfortable with pasting or preparing JSON word lists
- Wants lightweight daily review instead of a full-featured vocabulary platform

## 3. MVP Success Criteria

- A user can import a valid JSON word list without editing the database manually
- Imported words are persisted locally and survive app restarts
- The user can finish a daily drill session using keyboard-first interaction
- Wrong answers reappear later in the same session
- The app resumes the current day session after restart
- Theme and title bar follow Windows light/dark mode
- No obvious secret files, local databases, or build outputs are committed to Git

## 4. Current Status

Implemented now:

- WPF desktop shell with Home, Settings, Import, Drill, Feedback, Completion pages
- JSON import with validation, conflict detection, skip/overwrite handling
- Direct pasted-JSON import in addition to file import
- SQLite persistence for words, review progress, session state, and logs
- Daily queue build, wrong-answer reinsertion, and simple spaced repetition
- Feedback page diff display
- Windows light/dark theme sync, including title bar dark mode
- Basic `.gitignore` coverage for local config, DB files, and build outputs

Known weak points worth addressing next:

- Database path is still under the executable directory; release builds should move to `%LocalAppData%\\Ftypo`
- Import is not wrapped in a transaction yet
- No automated tests yet for import, queue behavior, and session recovery
- Feedback diff is still simple index-based comparison, not edit-distance based
- Current import UX is usable but still fairly developer-shaped

## 5. MVP Scope

In scope:

- Local-only single-user app
- JSON word import
- Daily due queue
- Strict spelling judgment with normalized whitespace handling
- Same-day retry loop for wrong answers
- Persistent review progress
- Session recovery after app restart
- System theme sync

Out of scope:

- Cloud sync
- Multi-device or multi-user support
- Audio pronunciation
- Advanced SRS models beyond the current simple interval logic
- Word tagging, folders, and multi-book management
- Fuzzy matching or typo tolerance

## 6. Delivery Plan

### Milestone 1: Stabilize Core Flow

- Move DB storage to a user-writable app data directory
- Make import write operations transactional
- Re-check all page navigation and focus behavior
- Add a clean empty-state and import success flow

Acceptance:

- Fresh install can import words and start practice without manual setup
- App never traps the user on a page due to missing navigation or focus issues

### Milestone 2: Protect Data Integrity

- Add tests for JSON parsing and duplicate/conflict handling
- Add tests for queue reinsertion and completion rules
- Add tests for same-day resume behavior
- Add migration/version checks for future schema changes

Acceptance:

- Core rules are covered by repeatable tests
- Restarting during a session preserves usable progress

### Milestone 3: Polish Daily Use

- Improve feedback diff readability
- Improve import summary and conflict display
- Add clearer completion statistics
- Review typography, spacing, and responsive sizing for smaller windows

Acceptance:

- A normal daily drill session feels stable and understandable without developer knowledge

## 7. Git and Security Checklist

Current findings:

- A local `.env` file exists and contains a real API key
- `.env` is ignored, but the key should still be treated as sensitive local material
- `reasonix.toml` is also ignored and references environment-based secret loading, which is appropriate
- No secret value was found in tracked source files during the current scan; the exposed value was in local `.env`

Required actions:

- Keep `.env`, `.env.*`, `*.local`, and local database files out of Git
- Rotate the current API key if it has been shared outside the local machine or pasted into external tools
- Avoid storing release-time secrets in `appsettings.json`, source code, or checked-in TOML/JSON files

## 8. Pre-Release Checklist

- [ ] Database path moved out of the executable directory
- [ ] Import wrapped in a transaction
- [ ] Basic tests added for import/session/queue rules
- [ ] Empty-state, import page, feedback page, and resume flow manually verified
- [ ] Publish build tested on a clean Windows machine
- [ ] No secrets or local runtime files included in `git status --ignored` review

## 9. Suggested First Post-MVP Iterations

- Support single-word quick add inside the app
- Add optional export/backup of the SQLite database
- Improve diff rendering with insert/delete alignment
- Add lightweight statistics such as streak, due today, and completion history
