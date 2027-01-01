![KleeneStar](https://raw.githubusercontent.com/kleenestar-project/.github/main/docs/assets/img/banner.png)

# KleeneStar Backup, Recovery and Archiving

## Backups

A SQLite installation backs itself up (`WebMaintenance/DatabaseBackups`):

|Setting (`Database:` in `kleenestar.core.settings.json`) |Default       |Meaning
|---------------------------------------------------------|--------------|-----------------------------------------------
|`BackupDirectory`                                        |`data/backup` |where the backups are written
|`BackupIntervalHours`                                    |`24`          |hours between two automatic backups; `0` switches them off
|`BackupKeep`                                             |`14`          |how many are kept; older ones are removed

- **Consistent while running.** A backup is `VACUUM INTO` - a copy of the database as one transaction sees it, taken without stopping the installation; no write is half in it.
- **Checked.** Every backup passes SQLite's `PRAGMA integrity_check` before it counts; one that does not is removed and the failure logged - a backup is never a promise it cannot keep.
- **Never overwritten.** Each backup is a new file `kleenestar-yyyyMMdd-HHmmss.db`.
- **Scheduled** by the automation worker's hourly housekeeping (`RunDue`); a failing backup is logged and does not stop the queue.
- **On demand:** `POST /api/1/maintenance/backups` (installation administrators); `GET` lists them. The endpoint never serves a backup's content - a copy of the whole database is taken from the server's disk, not downloaded through the application.
- SQLite is the only database a provider exists for today. An installation with a provider of its own backs its database up with the tools of that database; the endpoint says so.

**In the settings.** *Settings → System → Database settings* shows the connection (secrets of the connection string masked), the applied and pending migrations, the largest tables and, for SQLite, the backup directory, the schedule and the latest backups, with a button that takes one now (`POST /api/1/maintenance/backups`).

## Restoring

1. Stop the installation.
2. Keep the current database aside (`data/db/kleenestar.db` and its `-wal`/`-shm` files).
3. Copy the chosen backup to `data/db/kleenestar.db`.
4. Start the installation in the version that wrote the backup, or in a newer one, which migrates it (see *Updating during the beta phase*). There is no search index to rebuild.

What a running installation recovers on its own after a crash:

|What                     |How
|-------------------------|--------------------------------------------------------------------------------------------
|automation jobs          |persistent queue; a job held by a dead worker is claimed again when its lease runs out; a resumed job continues after its last finished action (`KleeneStar.Automation/docs/kleenestar.automation.md`)
|creations from templates |an interrupted run is recovered at start (`RecoverInterruptedCreations`, `kleenestar.template.md`)
|approvals                |decisions are single per approver and step, concurrent decisions are re-decided on the new state (`kleenestar.approval.md`)

The migrations are tested to build the complete model from an empty database (`UnitTestRecovery`), and a backup is tested to hold the data and pass the check.

## Updating during the beta phase

**A beta version migrates the database of an earlier one.** The start applies the missing migrations before it serves anyone. Take a backup first: the way back to the earlier version is to restore it.

The migrations begin at `20261229172220_InitialCreate`, so a database of an alpha version with this migration is carried over as it is. Alpha versions did not migrate: a database with an earlier `InitialCreate` is refused and left unchanged, and the log names the recorded migration and says that this build cannot upgrade it. To move such an installation to the beta:

1. In the old version, export the workspaces (*Settings → General settings → General → Workspace export and import*, `kleenestar.transfer.md`). Accounts, groups, tenants and the settings of the installation are not part of the export.
2. Stop the installation and move the database aside (`data/db/kleenestar.db` and its `-wal`/`-shm` files). Keep it: the old version still opens it.
3. Start the beta version. It creates an empty database with the base data.
4. Create accounts, groups and tenants again, with the names they had, and then import the workspaces: the import maps them by id or name and creates none.

## Archiving

Archived objects (state `Archived`) leave the working lists and stay readable, searchable and restorable - nothing is deleted. The automation action **`archive [days]`** archives the object, or - with days - only when it is done and has not changed for that long. The retention rule of a service desk is one scheduled rule:

```
Trigger: schedule, every 1440 minutes, class Incident
Actions: archive 90
```

Finished automation jobs are pruned after 30 days; the audit log keeps its own retention (`kleenestar.audit.md`).
