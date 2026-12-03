# AR stage height problem (2026-12-01)

Symptom: the AR stage, shop stall and book look 20-30 cm ABOVE the real floor or table.
Finding: AR/ARStagePlacer.cs adds no vertical offset. It anchors exactly where ARCore's plane hit is, so the likely causes are ARCore's own height estimate (low parallax, glossy or featureless floors), a plane that floats above the real surface, or XR Origin setup (Camera Y Offset, scale, tracking mode, OpenXR also ticked).

ArHeight1 (installed 2026-12-01 and compiles; NOT yet tested on a device):
- AR/ARStagePlacer.cs: built on the newest placer (HintText, green/yellow ring). Picks the LOWEST upward-facing plane within 45 cm behind the nearest hit. All stage content hangs under a child "StageGround" of the anchor, moved by the trim. The trim is not applied to "Place in front of me". Logs one line "[AR] Placed. quality=..., camHeight=..., plane ..., trim=...".
- AR/ArStageSettings.cs (new): PlayerPrefs key kaiju.ar.heightTrim, +-50 cm, 2 cm steps, Changed event.
- Economy/ShopUI.Settings.cs: new "Table" row with < > on the Settings screen (row y 0.365). ArrowButton now takes a y argument.

XR setup checked 2026-12-01 (Battler.unity and Assets/XR, as saved on disk): XR Origin Camera Y Offset 0, Tracking Origin Mode Device, XR Origin and Camera Offset at position 0 / scale 1; Android loaders = ARCore only (OpenXR not ticked), Initialise XR on Startup on. No script moves or scales the XR Origin at runtime. So the XR setup is not the cause.
Device reading 2026-12-01 (Nothing A065, floor): quality=Surface, camHeight=1.27 m, plane 3.27 x 2.48 m, trim 0. Plausible for a phone at chest height, so ARCore's floor height looks right; the "floating" look may be visual (no contact shadow). Next: compare camHeight with a known phone height; if within ~5 cm, add a fake contact shadow instead of trimming. The debug overlay (GameController > Device Debug Overlay) now shows the last "[AR] Placed." line on screen.
Still to do on the device: scan sideways ~1 m before tapping; wait for the GREEN ring; read the "[AR] Placed." line (camHeight should be about 1.4 m for a phone held over a floor, about 0.4-0.6 m over a table).
Packages: AR Foundation / ARCore 6.3.5 installed; 6.5.1 exists (anchor duplicate fix) but nothing in the changelogs about plane height.
