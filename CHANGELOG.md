# Changelog

## 2.0.1

- Fixed: large trade reports could make a saved game unloadable ("A problem occured while trying to load the saved game").
  The saved report history now has a size limit. If it is reached, the oldest reports are not saved; a single very large
  report is saved without its nearby prices and, if still too large, with fewer lines.
- The saved workshop data has the same size limit.
- This update does not repair a save that already fails to load. Load an earlier save instead.
