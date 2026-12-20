# Saved lunar system

Annie wants to compose a Moon and edit individual habitats before Play. Save Moon entries with references to persistent cylinder instances. Each entry owns placement and motion. The instance owns geometry and a cap prefab override. Only enabled entries participate. A single preselected target owns drone, gravity, water, sky, Sun and global shadows. No in-flight switching.

## Approaches

Saving generated chunks makes regeneration destructive and duplicates scene data. A runtime-only builder loses authoring changes. The approved approach keeps saved instances with disposable Scene drawings and builds full chunks only for the flight target. Relative orbital poses feed the existing scaled flight pass for the others. Preserve floating origin and local +Z physics.

Start with one 4 km radius, 32 km long cylinder. Keep a 4 km projected gap over the swept shell, including cap attachments, independent of the 100 km physical clock. Preserve the existing Moon maps, Earth parallax and eclipse behavior. Dome art comes from its own workstream.
