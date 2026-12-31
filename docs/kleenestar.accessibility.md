![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Accessibility Concept

KleeneStar is operable by everyone who works with it: with a keyboard alone, with a screen reader, with enlarged text and with low vision. The binding measure is **WCAG 2.1, conformance level AA**. It holds for the core, for the customer portal and for every plugin, and it holds for a new page from its first version on. Accessibility is a property of the function, not an addition to it: a page that misses a rule of this document is unfinished.

This document lays down *how* the measure is met. Each section names the rule, the means to use and the criterion of WCAG behind it. Where a means is named, it is the only one: a second way to build a dialog, a selection or a focus ring is a second thing to keep accessible.

The rules use *must* for what is binding and *should* for what may be left out for a reason that is written down beside the code.

## Responsibilities

Most of what makes a page accessible is not written in KleeneStar. The controls of WebExpress bring roles, keys, focus and contrast along, and KleeneStar supplies what only the application knows: the names, the order, the meaning of a color. The line between the two decides where a defect is repaired.

|Concern   |WebExpress provides                                                |KleeneStar supplies
|----------|-------------------------------------------------------------------|--------------------------------------------------------------------------------------
|Keyboard  |tab stop, role and keys of every control                           |an action through `PrimaryAction` or `Uri`, never a click handler on a passive element
|Focus     |start, return and restoration of the focus, the focus ring         |a sensible order of the fields; no focus of its own
|Names     |the link between label and field, texts of its own buttons         |label, tooltip, alternative text and page title, in every language
|Ids       |ids that are unique within one request                             |a range of its own for every part a later request renders
|Color     |tokens that are readable on every surface                          |the choice of the token by purpose; themes that keep the ratios
|Structure |landmarks, level one and two of the headings, language of the page |headings from level three on, lists and tables with column names
|Messages  |live regions for notifications, forms and result counts            |a text that says what happened and what to do

**A gap of a framework control is repaired in WebExpress**, never by a script or a stylesheet rule in KleeneStar. The repair then serves every application and every plugin, and it is held by a test of the framework. The one exception is *The bridge* below, and it is not extended.

## Keyboard

Everything a pointer can do must be possible with the keyboard alone (2.1.1), and the focus must be able to leave every control again (2.1.2). This is achieved by using the controls as they are meant: an element that acts is a button or a link, and nothing else is made clickable.

|Element          |Built with                                                                                                       |Keys
|-----------------|-----------------------------------------------------------------------------------------------------------------|----------------------------------------------------------------------------------------------------
|Navigation       |`ControlLink` with `Uri`                                                                                         |Tab, Enter
|Action           |`ControlButton` or `ControlLink` with `PrimaryAction`, without `Uri`                                             |Tab, Enter, Space
|Tile that acts   |tile card with `PrimaryAction`                                                                                   |Tab, Enter, Space
|Menu             |`ControlDropdown`                                                                                                |Enter opens, ArrowUp and ArrowDown, Home, End, Escape closes
|Choice           |`ControlFormItemInputSelection`, `ControlDataFormItemInputSelection`, in scripts `kleenestar.core.Choice.create` |typing searches, ArrowUp and ArrowDown move through the entries, Enter chooses, Escape closes
|Search box       |the search of the page header                                                                                    |ArrowUp and ArrowDown through the suggestions, Enter opens or searches, Escape closes
|Tabs             |the tab controls                                                                                                 |arrow keys, Home, End
|Table            |`ControlDataTable` or `ControlTable`                                                                             |Enter and Space on a column name sort; ArrowUp, ArrowDown, Home and End select a row, Enter opens it
|Board card       |the Kanban control                                                                                               |Enter or Space selects, Alt with an arrow key moves the card
|Backlog row      |the Scrum control                                                                                                |ArrowUp and ArrowDown select, Alt with ArrowUp or ArrowDown changes the rank
|Dashboard widget |the dashboard control                                                                                            |arrow keys on the grip move the widget
|Divider          |the split control                                                                                                |arrow keys, Home, End

The following rules apply to code of its own:

- **An element with a click handler must be a `<button>` or a link with an address.** The framework makes an element operable that carries `PrimaryAction`; it cannot know of a handler a script attaches. A `<div>`, a `<span>` or an icon with a handler is not permitted.
- **Dragging must never be the only way.** What can be dragged must also be moved by keys, by an entry of a menu or by a field of a dialog.
- **Hovering must never be the only way.** An action that appears on hovering appears on focus too, and it stays while the pointer or the focus is on it (1.4.13).
- **Single letters must not be shortcuts.** A shortcut contains Ctrl or Alt, or works only while its control has the focus (2.1.4).
- **The tab order is the order of the document.** A `tabindex` greater than zero is not permitted (2.4.3). A part that is folded or hidden must leave the tab order, by `hidden`, `display: none` or `visibility: hidden`; moving it out of sight is not enough.

## Focus

The focus tells a keyboard user where they are. It must be visible at every moment (2.4.7), it must move only when the reader caused it (3.2.1), and it must never be lost, which happens whenever the focused element is removed or disabled (2.4.3).

|Situation                             |The focus goes to
|--------------------------------------|---------------------------------------------------------------------------------
|A dialog with fields opens            |the first form field that is visible and enabled, in the title bar or in the body
|A dialog without a field opens        |the button that cancels or closes it, in the footer
|The content of a dialog arrives later |the same target, unless the reader pressed a key or clicked in the meantime
|A dialog closes                       |the element that opened it, or the button of the menu it was opened from
|A wizard turns a page                 |the first field of the new step; without one, the button that leads on
|A form is refused                     |the first field marked `aria-invalid="true"`
|A table turns a page                  |the button that was pressed, or the current page when that button is gone
|A tile is chosen                      |stays on the tile
|A card is moved                       |stays on the card
|A sign-in fails                       |stays in the password field

The framework carries all of this out. **A dialog of KleeneStar does not set the focus itself**, and it does not put `autofocus` on a button: a handler of its own takes precedence over the framework, and a dialog that asks before it deletes would then start at the button that deletes. A dialog influences the start by the order of its fields alone.

A script that replaces a region while the focus is in it must bring the focus back. It encloses the change with `webexpress.webui.FocusEntry(region, fallback)`, whose `begin()` remembers the place and whose `end()` returns to it or moves on to the fallback.

**The focus ring** is drawn by the rule `:focus-visible` of the framework, two pixels wide in `--wx-focus-ring-color`. The token follows the link color, which is readable in every theme, and it changes with the surface: in the page header and on a row filled with the primary color it takes the color of the text there. Three rules follow:

- A ring must be drawn in `--wx-focus-ring-color`, never in `--wx-primary`. The primary color is a fill; in a pastel theme or with a pale accent color nothing of the ring would be left.
- `outline: none` is permitted only where another element shows the focus instead, for example the frame around a text field.
- A container with a filled background of its own must set `--wx-focus-ring-color` to a color with a ratio of 3:1 against that background.

## Names and Structure

A screen reader announces what an element is called, not what it looks like. Every field, every button, every link and every picture that says something must therefore have a name (1.1.1, 4.1.2), and it must be the name a sighted person reads (2.5.3).

|Element                  |Name comes from                                                         |Rule
|-------------------------|------------------------------------------------------------------------|-----------------------------------------------------------------
|Form field               |`Label`                                                                 |always set; `Placeholder` is an example and never replaces it
|Explanation of a field   |`Help`                                                                  |for a format or a limit the label does not tell (3.3.2)
|Mandatory field          |`Required`                                                              |never by a color or an asterisk in the label alone
|Button or link with text |the text                                                                |says what happens or where it leads, also when read alone (2.4.4)
|Button with an icon only |`Tooltip` or `Title`                                                    |always set; it names the action, not the icon
|Picture with content     |`ControlImage.Alt`                                                      |says what the picture shows
|Picture beside its text  |no `Alt`; in scripts `alt=""`                                           |is decoration and is passed over
|Editor                   |the label of its field, in scripts `data-label`                         |two editors on a page never have the same name
|Page                     |`[Title("…")]`                                                          |on every page, also on one that only redirects (2.4.2)
|State, category, class   |its icon and its name, through `WebControl/ChoiceIcon` and `ObjectIcon` |never by color alone (1.4.1)

All of these are keys of the translation files, in English and in German. When a name has to say more than the visible text, for example the number of unread messages, the addition is a text with the class `visually-hidden` beside it. An `aria-label` that differs from the visible text is not permitted, because someone who controls the page by voice says what they see.

**Headings** form the outline of the page (1.3.1). Level one is the application and level two the page or the title of the dialog; the framework writes both. A card or a section below is level three, its parts level four. No level is left out. A heading that should look smaller keeps its level and takes the look by a class (`Classes = ["h4"]`).

**Tables** are used for data with column names and never for layout. A column that holds only a symbol or a menu still has a name.

**The language** of the page is set by the framework from the culture of the request (3.1.1). A text must not be concatenated from translated and untranslated parts.

**Known data about the person** is named to the browser (1.3.5): a field for the user name carries `autocomplete="username"`, one for the password `current-password` or `new-password`, one for a code `one-time-code`.

### Ids of Parts Rendered Later

A label names its field by an id, so an id must occur once per page (1.3.1, 4.1.2). WebExpress counts the ids of its controls anew for every request. A part of a form that a later request renders, such as a step of a wizard, would repeat the ids of the page around it, and its labels would name the fields of another step.

An endpoint that renders form parts must therefore call `FormPartIds.Begin(n)` (`WebRestApi/FormPartIds`) before it creates the first control. The number is fixed per part and unique among the parts that can stand on one page together; each number has a range of 4096 ids.

|Endpoint                      |Part and number
|------------------------------|---------------------------------------------------
|`Objects/Form`                |object 1, values 2, security level 3
|`Fields/Form`                 |settings 1
|`Templates/Form`              |presets 1, security levels 2
|`Imports/{workspacekey}/Form` |source 1, mapping 2, schedule 3, every other step 4
|`Transfers/Form`              |classes 1, every other step 2
|Portal `RequestWizard`        |choices 1, details 2

A new endpoint enters its numbers in this table.

## Color and Contrast

Text must have a contrast of at least **4.5:1** against what lies behind it (1.4.3). Everything else that has to be recognized, such as the frame of a field, an icon that carries meaning or the focus ring, must have at least **3:1** (1.4.11). The ratio must be reached on the hardest surface the element can stand on, not on white: that is `--wx-secondary-bg`, which is `#e9ecef` in the light and `#343a40` in the dark scheme.

A color is therefore never written as a value but taken from a token, and the token is chosen by purpose:

|Purpose                              |Token                                                                            |Minimum
|-------------------------------------|---------------------------------------------------------------------------------|-------------------
|Text                                 |`--wx-body-color`                                                                |4.5:1
|Secondary text, hints, captions      |`--wx-secondary-color`                                                           |4.5:1
|Link                                 |`--wx-link-color`                                                                |4.5:1
|Text on a tint of the primary color  |`--wx-primary-text-emphasis`                                                     |4.5:1
|Warning in text, for example overdue |`--wx-danger-text-emphasis`                                                      |4.5:1
|Text on a fill of the theme          |the token of the fill, `--wx-primary-contrast`, `--wx-danger-contrast` and so on |4.5:1
|Text on a color from the data        |calculated, see below                                                            |4.5:1
|Frame of a field                     |`--wx-form-border-color`                                                         |3:1
|Focus ring                           |`--wx-focus-ring-color`                                                          |3:1
|Fill of buttons, chips, active rows  |`--wx-primary`, `--wx-success` and so on                                         |never used for text

- **A fill and its text belong together.** A rule that sets `background: var(--wx-primary)` must set `color: var(--wx-primary-contrast)`. A fixed white is not permitted: the seasonal themes fill with pastels, on which white has a contrast below 2:1.
- **The color of a state, a category or a class stands on a glyph, a border or a chip, never on text.** These colors are chosen freely, and most of them are not readable as text. A chip (`ks-co-chip`, `ks-field-chip`, `ks-person-status`, `ks-transfer-state`) is filled with 14 % of its color and framed with 55 % of it; its glyph has the color itself, its text is `--wx-body-color` (`UnitTestAccessibility.TextNeverTakesTheColorOfAState`).
- **The text on a color from the data is calculated**, on the server by `AppearanceStyle.ContrastOn`, in scripts by `webexpress.webui.ContrastColor.style(fill)`, which returns the fill together with the black or white that reads on it.
- **Color must never be the only sign** (1.4.1). A state carries its icon and its name, a chart its legend, an invalid field its message.
- **Transparency must not lower a contrast.** Text is not made paler by `opacity`; the token for secondary text exists for that.

### Themes and Accent Colors

A theme must keep every ratio of the table above in both schemes and on `--wx-body-bg`, `--wx-secondary-bg` and `--wx-tertiary-bg`. A theme that changes its surfaces must check `--wx-form-border-color` too and set it where the value of the framework falls below 3:1. `UnitTestThemes.ColorsKeepTheContrast` measures every theme of `KleeneStar.Theme`; a plugin that ships a theme adopts the test.

The accent color of the profile is free. `AppearanceStyle` derives a readable link color and the text on the accent from it, so that no choice of a user makes a page unreadable to them.

## Errors and Messages

A message must reach a person who does not look at the place where it appears (4.1.3), and an error must say in words what is wrong and how to correct it (3.3.1, 3.3.3).

|Message                   |Means                                                                                |Announced as
|--------------------------|-------------------------------------------------------------------------------------|---------------------------------------
|Something happened        |`CoreHub.AddNotification`                                                            |alert
|A form was refused        |`Validate…` attributes, `RestApiRefusal`; the form lists the errors above its fields |alert; the field carries `aria-invalid`
|A form was saved          |the confirmation of the form                                                         |status
|Number of results         |the search and table controls                                                        |status
|A script reports progress |an element with `role="status"` that is on the page before its text is               |status

A live region must be in the document before its content changes; a region that is inserted together with its text is not announced. A deletion that cannot be undone must be confirmed in a dialog (3.3.4), which starts at *Cancel*. Choosing a value in a field must not send a form or leave the page (3.2.2).

## Zoom, Reflow and Motion

A page must remain usable at a width of **320 CSS pixels**, which equals 400 percent zoom on a common screen, without scrolling sideways (1.4.10). Tables, boards, the Gantt chart and spreadsheets are exempt because their meaning needs two dimensions; they scroll within a container of their own and never move the page.

- Sizes of text and spacing are given in `rem` or `em`, so that they follow the font size of the browser and of the profile (1.4.4).
- A box that contains text has no fixed height. It grows when the text wraps or its spacing is increased (1.4.12).
- Animations respect `prefers-reduced-motion` and the choice *Motion* of the profile (`kleenestar.appearance.md`). Nothing flashes more than three times per second (2.3.1), and what moves by itself for longer than five seconds can be paused (2.2.2).

## The Bridge

KleeneStar also runs on packages of WebExpress that do not yet contain all of the behavior described here. For these packages the application carries a bridge: the script `Assets/js/kleenestar.core.accessibility.js` and the stylesheet `Assets/css/kleenestar.accessibility.css`, named by `WebInclude/IncludeAccessibility`. The portal embeds the same two files, because an include reaches the pages of its own application only.

Every part of the bridge must leave an element alone that is already right, so that it can run beside a framework that does the same.

|Part of the bridge                                 |Stands in for
|---------------------------------------------------|--------------------------------------------------------------------------------------------------------------
|Tab stop, role and keys of elements with an action |`Controller` in `webexpress.webui.js`
|Start, return and restoration of the focus         |`FocusEntry`, `webexpress.webui.modal.js`, `webexpress.webapp.restwizard.js`, `webexpress.webui.pagination.js`
|Text alternative of decorative pictures            |the selection, suggestion and dropdown controls
|Name of the comment category                       |`webexpress.webapp.comment.composer.js`
|Name of the text area of an editor                 |`webexpress.webui.editor.js`
|Colors of links, secondary text and overdue times  |the tokens in `webexpress.webui.css`, `webexpress.webui.sla.css`
|Folded sections outside the tab order              |`webexpress.webui.section.css`

The bridge is closed: no part is added to it. It is removed as a whole once the oldest supported package contains `FocusEntry` in `webexpress.webui.js`. The removal covers the two files, both `IncludeAccessibility` classes, the `EmbeddedResource` entries of `KleeneStar.Portal.csproj`, the text `accessibility.comment.category` and the tests that name them.

## Acceptance

A change of the user interface is accepted when it passes the following checks on a running host. They are done for every page, dialog and wizard step the change touches, in the core and, where it is concerned, in the portal.

|Check    |Procedure                                                                                                                         |Passed when
|---------|----------------------------------------------------------------------------------------------------------------------------------|---------------------------------------------------------------------------------
|Rules    |axe-core with the rule sets WCAG 2.0 and 2.1, levels A and AA, in the light and the dark scheme; also with menus and dialogs open |no violation
|Keyboard |the whole task with Tab, Enter, Space, arrow keys and Escape, without a pointer                                                   |every step is possible and the focus is visible at each stop
|Dialogs  |open and close every dialog                                                                                                       |start and return of the focus follow the table in *Focus*
|Names    |the accessibility tree of the browser, or a screen reader                                                                         |every control has a name and a role, and no name stands for two different actions
|Themes   |the page in one seasonal theme besides the default                                                                                |text and focus ring keep the ratios
|Reflow   |a viewport of 320 CSS pixels                                                                                                      |the page does not scroll sideways

axe-core is a tool of the person who checks and not a dependency of a repository. A rule set finds missing names and poor contrast; it does not find a focus that disappears, which is why the walk with the keyboard is not optional.

A deviation is rated by its effect:

|Severity |Effect                                                               |Consequence
|---------|---------------------------------------------------------------------|-----------------------------------------
|Critical |a task cannot be completed by keyboard or with a screen reader       |the change is not released
|Serious  |a task is completed with great difficulty, or a text is not readable |the change is not released
|Moderate |an orientation is missing, the task remains possible                 |repaired with the next change of the page
|Minor    |a best practice beyond WCAG 2.1 AA                                   |recorded as an issue

## Tests

The rules that can be checked without a browser are held by tests. A new rule of this document gets its line here together with its test.

|Rule                                                          |Test
|--------------------------------------------------------------|-------------------------------------------------------------------------------------------------------------
|Form parts have ids of their own, pages have a title          |`KleeneStar.Core.Test/WebInclude/UnitTestAccessibility`
|Text on a fill of the theme is never a fixed white            |`KleeneStar.Core.Test/WebInclude/UnitTestAccessibility`, `WebExpress.WebUI.Test/JsTest/css.contrast.test.mjs`
|Accent colors and text on state colors are readable           |`KleeneStar.Core.Test/WebTheme/UnitTestAppearanceStyle`
|Every theme keeps the ratios                                  |`KleeneStar.Theme.Test/UnitTestThemes`
|Language, title and unique ids on the pages of a running host |`KleeneStar.Test/UnitTestAccessibility`
|The bridge is complete, translated and equal in the portal    |`UnitTestAccessibility`, `KleeneStar.Portal.Test/WebInclude/UnitTestPortalAccessibility`
|The bridge leaves alone what is already right                 |`KleeneStar.Core.Test/Assets/accessibility.test.mjs` (`node --test`)
|Tokens, field frames and focus ring of the framework          |`WebExpress.WebUI.Test/JsTest/css.contrast.test.mjs`
|Keys and focus of the framework                               |`WebExpress.WebUI.Test/JsTest/keyboard.focus.test.mjs`
|Names, wizard steps and messages of forms                     |`WebExpress.WebApp.Test/JsTest/keyboard.name.test.mjs`, `control.restform.view.test.mjs`

## Related

- [Appearance](kleenestar.appearance.md): theme, scheme, accent color, font size and motion chosen by the reader.
- [Themes](../../KleeneStar.Theme/docs/kleenestar.theme.md): the seasonal themes and how to add one.
- [Forms](kleenestar.form.md): the masks whose labels and messages these rules govern.
