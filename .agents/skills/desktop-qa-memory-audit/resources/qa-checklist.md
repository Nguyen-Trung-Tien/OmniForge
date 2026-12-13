# Desktop QA & Memory Audit Checklist
- [ ] Zero synchronous File/Directory I/O on UI thread
- [ ] CancellationToken propagated to all async methods
- [ ] UI Virtualization active for > 50 items
- [ ] Win2D CanvasControl resources disposed on Unloaded
- [ ] All 5 UI states implemented and verified
- [ ] Zero Unicode emojis in XAML/C#/.resw
