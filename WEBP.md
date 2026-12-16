# WebP textures

Textures/Items/*.webp is the source and shipping format. The existing 26 WebP
files are kept byte-for-byte; no PNG is needed in the Textures tree. The game
normally ignores WebP, so ModEntry.Assets calls WebpTextures before the mod
consumes the sprite dictionary. The loader uses the game-provided mod file API
and a scalar managed decoder. It supports still VP8, VP8X/ALPH and VP8L; animated
WebP is intentionally not accepted.

Add new still sprites directly under Textures/Items with an ASCII file stem;
the build creates WebpTextures.txt automatically. Keep that generated file
and the decoder notices with the installed mod. The loader keeps pixels
readable for the game's item shape computation, with point filtering and no
mipmaps. Loaded N/N item sprites from WebP is logged on load.

    dotnet msbuild .\Saturday.csproj -restore -t:Install -p:Configuration=Release -p:InstallDir=C:\temp\PGST-WebP

Use a clean destination for distribution, because the install target copies
new files but does not delete stale build assets.
