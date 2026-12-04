# Packaging assets

`kagero-hd-millennia.desktop` is the entry the AppImage carries; `package.env` one level up
names the port to Verdite Core's packaging scripts. `verdite2.desktop` is leftover
from the King's Field packaging and is not what this port ships.

`kagero-hd-millennia.png` (256×256) and `kagero-hd-millennia.ico` (16, 32, 48, 64, 128, 256) are the
port's icon, made from `Icon.jpg` at the repo root. The `.ico` is the executable's
icon: `Deception.csproj`, the launcher, and the Windows stub. The `.png` is the
window icon, and the picture the AppImage puts under the `kagero-hd-millennia` app id.

The fork currently retains the upstream artwork, renamed to its own app id.
An original Kagero HD Millennia icon remains a later art task.
