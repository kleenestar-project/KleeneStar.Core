# Imports

A workspace takes data from other systems as objects: by hand or on a schedule, with a mapping of
the source's columns to the attributes of a class. Imports are a setting of the workspace (cog menu,
*Imports*) and belong to its administrators. They are not the workspace transfer
(`kleenestar.transfer.md`), which moves whole workspaces between installations and is the
installation administrator's.

## An import

|Part          |Meaning
|--------------|-------------------------------------------------------------------------------
|Source        |A source type with its settings. Fixed after creation, as is the class
|Class         |A class of this workspace; an import writes nowhere else
|Key column    |Identifies a row across runs
|Mapping       |Column per attribute: summary (required), description, assignee, class fields
|Behavior      |Create and update, only create, only update
|Schedule      |By hand, every *n* minutes (at least 5), daily, weekly; server time

## Pages

Built like the approval policies: the overview lists the imports (search, table or list with the
import beside it, filters and the imports in the sidebar, pager); adding, editing, running and
deleting happen in modals. An import's page shows its connection, schedule, mapping and runs.

One wizard (`ImportWizard`) sets an import up and changes it: source (name, class, source type),
connection, mapping, schedule, time. All steps after the first are rendered by
`/api/1/imports/{key}/form?part=` from the answers so far: the mapping step reads the source, shows
an example value per column, preselects columns named like an attribute and tells when the source
cannot be read; the time step appears for daily and weekly only. Class and source type are fixed
after creation. An import cannot be saved without a key column and a summary column.

## Runs

- A row is found again through the key column only (`ImportLink`), never by its content, so an
  import changes only objects it created itself.
- Rows that disappear from the source leave their objects untouched.
- A row is converted completely before anything is written; a refused row (missing required value,
  unknown option, person or priority, taken unique value) is reported and leaves no trace.
- A mapped column the source no longer has stops the run: it would otherwise empty the attribute.
- A blank cell of a mapped attribute empties it.
- New objects get the class's default security level and the entry state of their workflows.
  Workflow states are never imported, nor files, pictures, passwords, calendar, range and
  cascading fields.
- A run acts on behalf of whoever saved the import last and fails once that account no longer
  administers the workspace. History, automation and search behave as for a person's edits; the
  notifications of the single objects are silenced.
- Whoever starts a run by hand gets a pop-up when it starts and ends, and an entry of the
  notification center (topic *Operations*), both leading to the import, whose table of runs is the
  report (`ImportNotices`). Scheduled runs notify nobody.
- One run at a time per import, also across replicas (`LockedUntil`). The last 50 runs are kept.

## Sources

|Key        |Reads                                      |Settings
|-----------|-------------------------------------------|---------------------------------------
|`csv`      |CSV with a header line, UTF-8              |file or address, delimiter
|`json`     |An array of objects                        |file or address, dotted path
|`database` |The result of a query                      |connection name, query

A **file** lies in `data/import/<workspace key>/` on the server, put there by whoever delivers it
or uploaded by a workspace administrator; a workspace reads no other directory. CSV imports have a
drop zone for `.csv` and `.txt` (`/api/1/imports/{key}/upload`, limit `MaxSizeMegabytes`): in the
wizard it enters the file name, on the page of an import (`?id=`) the import reads that file from
then on (the page is read again). A refused file is told with the reason. The zone is WebExpress's
`ControlUpload` (`TargetField`, `ReloadOnSuccess`). A file of the same name is replaced. An **address** is http or https; addresses of the host itself
and link-local ones are refused unless `AllowLocalAddresses` is set. A **database** connection is
defined by the operator and names the workspaces that may use it; workspace administrators never
enter connection strings. The query runs with the rights of the configured account, so give that
account only what those workspaces may see. SQLite files are opened read-only; for SQL Server the
SQL Server provider assembly has to be deployed.

## Installation settings

`Plugins:kleenestar.core:Import`:

```json
"Import": {
  "Directory": "import",
  "AllowLocalAddresses": false,
  "MaxSizeMegabytes": 32,
  "MaxRows": 10000,
  "Connections": {
    "crm": { "Provider": "SqlServer", "ConnectionString": "…", "Workspaces": "SALES,SUPPORT" }
  }
}
```

## Adding a source from a plugin

A **public sealed** class with a public parameterless constructor implementing
`KleeneStar.Core.WebDataImport.IImportSource` is offered as soon as the plugin is loaded
(`ImportSourceManager`, a `PluginTypeCatalog`). `Settings` names what the wizard asks for (values are
stored with the import), `Read` returns columns and rows as text. Texts are i18n keys of the
plugin, `Icon` marks its entry in the choice. A source must keep to what a workspace administrator may see: no free server paths, no
credentials as settings.

## Data

`ImportDefinition`, `ImportLink` (both travel with a workspace export), `ImportRun` (runtime log).
Definitions are audited.
