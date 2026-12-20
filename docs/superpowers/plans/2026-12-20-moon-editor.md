# Moon editor implementation plan

**Goal** Compose saved cylinders and choose one before Play in Unity 2022.3.

- [ ] Add tests/moon-editor for projected support, clock independence and scene references. Run dotnet run --project tests/moon-editor and python tests/moon-editor/scene.py against the baseline. Expect missing geometry API and Moon.
- [ ] Implement LunarOrbitMath support using the axis/plane dot product. Add Moon and CylinderDesign, one scene entry and a prefab. Check default and tilted bounds with the same tests.
- [ ] Have WorldBootstrap build just the designated design. Use LunarOrbitSky to transform relative poses and issue visual-only draws after the globe. Bind cap meshes to the same local matrices in each path.
- [ ] Add MoonEditor, disposable Scene rendering, handles, selection, Undo and prefab insertion. Check that operations leave authored children intact.
- [ ] Run syntax, scene and math checks. In a disposable Unity checkout exercise A/B persistence and owner isolation, then existing lunar lighting checks with one default entry. Record anything unrun.
