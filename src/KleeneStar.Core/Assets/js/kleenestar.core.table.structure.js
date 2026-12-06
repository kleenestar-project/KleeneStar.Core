/**
 * The cell template of the structure rows of the object tables - the rows of folders, groups
 * and classes a hierarchy path draws (RestApiObjectKindTable.StructureCellType). Such a row is
 * no record: a cell names its template itself, which takes precedence over the template of its
 * column, so the inline editor of the column does not reach it. The cell shows its text only;
 * kleenestar.css lets the first one span the row.
 */
webexpress.webui.TableTemplates.register("kleenestar-structure", (value) => value == null ? "" : String(value));
