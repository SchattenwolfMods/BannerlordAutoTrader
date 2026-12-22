# Changelog

## [Unreleased]

- Buttons keep their native proportions: the inventory report button is 64 high, the run arrows are larger and the three tabs have the left, centre and right shapes.
- Trade report: item pictures are no longer squashed, rows are higher, and the window border no longer has a black band. The list shows whole rows only; the window is a little higher.

## [2.0.1]

- Fixed: large trade reports could make a saved game unloadable ("A problem occured while trying to load the saved game").
  The saved report history now has a size limit. If it is reached, the oldest reports are not saved; a single very large
  report is saved without its nearby prices and, if still too large, with fewer lines.
- The saved workshop data has the same size limit.
- Fixed: the "never visited" placeholder for a workshop no longer starts the 7-day hold, so the first plan after a visit is not postponed.
- This update does not repair a save that already fails to load. Load an earlier save instead.
