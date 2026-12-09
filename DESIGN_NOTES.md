# UI implementation notes

## Design read
- ENERGY: 3/10. Professional academic administration tool, restrained but not flat.
- RHYTHM: 3/10. Strong section headers, compact data tables, quieter forms and distinct KPI hierarchy.
- MOTION: 1/10. Immediate feedback and hover/focus states; no ornamental animation.

## Tokens
- Brand navy: `#0D3E7C`
- Primary blue: `#1579E6`
- Cyan accent: `#5BAFF9`
- Deep background: `#071B33`
- Surface: `#102B4A`
- Raised surface: `#17385C`
- Text: `#F3F7FC`
- Muted text: `#A9BCD2`

The liquid-glass reference is interpreted as a translucent visual language for the
navigation/header and limited highlighted surfaces. Dense tables and data-entry forms
stay opaque enough to preserve text contrast and focus visibility. This avoids using
glass effects on every control and keeps the application usable for long sessions.

## Applied UX rules
- Each business area has its own tab.
- Form labels remain visible; failed validation keeps entered values.
- Tables use full-row selection, alternating row surfaces and visible headings.
- Students and courses are archived instead of hard-deleted.
- Payments are append-only from the app and store their own currency conversion rate.
- Payment insertion checks the remaining AFN balance inside a serializable transaction.
- Search, export and registration-slip preview controls have explicit actions.
- Empty databases show empty tables rather than invented sample records.
- The three language choices and two display currencies are saved in AppSettings.
