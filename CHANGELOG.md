# Changelog

## [1.0.0] - 2026-12-11
- Extracted `DeskSimKit` into a standalone Unity Package Manager (`com.ram.desk-sim-kit`) package.
- Zero-dependency `Runtime/` assembly with `DeskSimSession`, `DeskSimMath`, `DeskSimProfile`, `DeskSimHost`, `DeskSimHud`, and seam interfaces (`IDeskSimInputSource`, `IDeskSimRig`).
- Optional `Adapters/InputSystem` (`com.unity.inputsystem`) and `Adapters/Meta` (`com.meta.xr.sdk.interaction` + `com.meta.xr.sdk.core`) assemblies gated by `versionDefines`, skipped automatically when absent.
- Editor tools for profile creation, status reporting, and `.unitypackage` export.
