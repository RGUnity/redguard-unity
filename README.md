![LogoBanner2_cropped_half](https://github.com/user-attachments/assets/9d254cda-1542-461c-af70-bc78d7100941)

# Redguard Unity




Redguard Unity is an open source project that intends to port _The Elder Scrolls Adventures: Redguard_ to the Unity game engine.

Despite beeing developed by a different team, it has similar goals to _Daggerfall Unity_ and aims for a faithful recreation of the original game in a new engine. It will feature vastly improved performance, more responsive controls, better graphical fidelity, and many other fixes to make the game more enjoyable.

For more details visit the [wiki](https://github.com/RGUnity/redguard-unity/wiki).

## Downloads
You can download the latest build on the [releases page](https://github.com/RGUnity/redguard-unity/releases) (currently Windows only)

## Native plugin compatibility

Use **Tools > rgpre > Update to Latest** to install native plugins, then restart
Unity so the Editor loads the updated library. Reimporting plugin files does not
unload an already loaded native library.

Typed RGM metadata requires a native build exporting `rg_get_world_rgm_runtime`
with RGRM v1 support (introduced in redguard-preservation commit
`0837a26fa7d6996d01ebec3a51e1071fbc013208`). The published `v0.21.0` release
predates that export. Until a release includes it, use a build containing that
commit to enable typed metadata. Older plugins still load worlds through the
legacy path and log one warning; walk maps, actor bounds, collision volumes,
local lights, ropes and flats from the typed interface remain unavailable.

## Project Status
This project is still in the earliest stages. At the moment, the focus is on making asset loaders such as for 3D models and textures.

In the current version, you can explore the entire island as Cyrus using a basic character controller. 

On the launcher you will also find a modelviewer, which allows you to inspect Redguard's 3D models (.3D, .3DC, .ROB files) as well as complete areas. You can even export any currently loaded object as a GLTF file.

***
You can also find us on [Discord](https://discord.com/invite/xjCCyqbxkp), [Twitter](https://twitter.com/RGUnity) and the [UESP](https://en.uesp.net/wiki/Mod:Redguard_Unity)
