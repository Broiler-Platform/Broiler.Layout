# Broiler.Layout Roadmap

**Status:** The extraction and measurement de-duplication projects are complete.
The remaining work is preview hardening and cleanup.

## Review the current revision

- The recorded first-preview review targets commit
  `6eaa76cc8fbe753ad2ba4db9f570f66256306c55`. The component has changed
  substantially since then, so a new release needs source review and a new
  attributable human decision.
- Complete dependency/license review and record static-analysis and
  vulnerability-scan evidence for the reviewed revision.
- Keep the README dependency and friend-assembly inventory aligned with the
  executable architecture tests.
- Delete `DocumentModeContext.IsQuirksHtml` and `IsQuirksDoctype`, now obsolete,
  with `DocumentModeContextTests` and `DocumentModeDoctypeTests`, once Broiler.HTML,
  Broiler.HtmlBridge and the Browser CLI call Broiler.Dom.Html's
  `HtmlDocumentQueries.IsQuirksMode` and `IsQuirksDoctype` instead. `CurrentQuirksMode`
  and the ambient-state bookkeeping stay.

## Resource hardening

- Establish CPU, allocation, nesting, and document-size baselines for malformed
  and adversarial layout inputs.
- Add stress/fuzz coverage for deep trees, extreme numeric values, large inline
  runs, tables, grid/flex interactions, anchor positioning, and repeated
  relayout.
- Define host-enforceable budgets or cancellation points where measurements show
  unbounded work.

## Active layout correctness

- Close the remaining absolute-position static-position and self-alignment WPT
  clusters.
- Complete vertical-grid fit-content and baseline behavior, plus the open
  multi-column layout cases.
- Finish vertical flow: map the margins of the boxes in it as their borders and
  padding are, together with the user-agent sheet of Broiler.HTML, whose
  `margin: 1em 0` relies on the difference; turn positioned boxes; and align
  text of different sizes on the middle of the line.
- Finish `position-try` fit geometry, state/cascade handling, and flip tactics.
- Keep focused unit/architecture checks and the affected WPT pixel/reftest
  clusters as CI gates for each correction; do not replace behavior evidence
  with roadmap status text.

## Transitional cleanup

- Remove dead and transitional code after dependent HTML/bridge refactors have
  stabilized.
- Reduce the internal friend-assembly surface when consumers can use owned
  projections instead of the concrete box tree.
- Track compiler/maintainability cleanup, including unused imports, eligible
  static members, and obsolete compatibility seams.
- Move the remaining CSS and HTML grammar out of Layout as ranked in
  `docs/css-dom-extraction-investigation.md`: next are `image-set()` and `srcset`
  syntax. `CssColor4` and `CascadeInvalidationSet` have already moved to Broiler.CSS
  and Broiler.CSS.Dom, and document-mode classification to Broiler.Dom.Html.

## Stabilization

- Freeze the public layout/environment contracts after consumer review.
- Add package-consumption, XML-documentation, API-compatibility, and
  cross-platform build gates.
- Re-run rendering/layout characterization before broadening the preview claim.
