"""Turns the generated source pictures into what the shaders read.

    python tools/textures/build_textures.py

foam.png    how long foam survives at a place, 0 (the middle of a hole) to 1 (a thick knot), tileable. The shader
            compares it with how much foam there is, so thin foam is a net and dense foam closes up.
leaves.png  four sprays of leaves: broad, small, ferns, vines. Colour runs on past the edges, so no rim shows.
splash.png  sixteen splashes: rows 1-2 bursts, row 3 fans to the right, row 4 mist. White, with the shape in alpha.
"""
from pathlib import Path
import numpy as np
from PIL import Image
from scipy import ndimage

HERE = Path(__file__).parent
OUT = HERE.parent.parent / "assets" / "textures"


def tileable(a: np.ndarray, band: int) -> np.ndarray:
    """Blends the far edge into the near one, so that the picture repeats without a seam."""
    for axis in (0, 1):
        a = np.moveaxis(a, axis, 0)
        n = a.shape[0] - band
        t = np.linspace(0, 1, band)[:, None]
        t = t * t * (3 - 2 * t)
        head = np.maximum(a[:band] * np.minimum(t * 2, 1), a[n:] * np.minimum((1 - t) * 2, 1))
        a = np.concatenate([head, a[band:n]])
        a = np.moveaxis(a, 0, axis)
    return a


def foam() -> None:
    a = np.asarray(Image.open(HERE / "foam-source.png").convert("L"), float) / 255
    a = tileable(a, 72)
    big = np.pad(a, 256, mode="wrap")
    solid = big > 0.42
    hole = ndimage.distance_transform_edt(~solid)
    thick = ndimage.gaussian_filter(big, 7)
    # Holes close from their rims inwards; knots outlast threads.
    value = np.where(solid, 0.52 + 0.48 * np.clip(thick * 1.25, 0, 1), 0.52 * np.exp(-hole / 26.0))
    value = ndimage.gaussian_filter(value, 0.8)[256:-256, 256:-256]
    # Every density should cover its share of the sea: spread the values evenly.
    order = value.ravel().argsort().argsort().reshape(value.shape) / value.size
    value = 0.35 * value + 0.65 * order
    Image.fromarray((np.clip(value, 0, 1) * 255).astype(np.uint8)).resize((512, 512), Image.LANCZOS).save(OUT / "foam.png")


def splash() -> None:
    a = np.asarray(Image.open(HERE / "splash-source.png").convert("L"), float) / 255
    n = a.shape[0] // 4
    y, x = np.mgrid[0:n, 0:n] / (n - 1) * 2 - 1
    rim = np.clip((1 - np.maximum(abs(x), abs(y))) / 0.10, 0, 1)
    out = np.zeros_like(a)
    for row in range(4):
        for column in range(4):
            cell = a[row * n:(row + 1) * n, column * n:(column + 1) * n]
            cell = np.clip((cell - 0.035) * (2.3 if row == 3 else 1.5), 0, 1) ** 0.8
            out[row * n:(row + 1) * n, column * n:(column + 1) * n] = cell * rim
    alpha = Image.fromarray((out * 255).astype(np.uint8))
    # One channel is all there is to it: the shader colours the water itself.
    alpha.save(OUT / "splash.png")


def leaves() -> None:
    a = np.asarray(Image.open(HERE / "leaves-source.png").convert("RGBA"), float)
    alpha = np.clip((a[..., 3] / 255 - 0.45) / 0.5, 0, 1)
    # The cut-out has a pale fringe: take the colour from two pixels further in.
    solid = ndimage.binary_erosion(a[..., 3] > 250, iterations=2)
    nearest = ndimage.distance_transform_edt(~solid, return_distances=False, return_indices=True)
    colour = a[..., :3][nearest[0], nearest[1]]
    alpha = ndimage.grey_erosion(alpha, size=(2, 2))
    Image.fromarray(np.dstack([colour, alpha * 255]).astype(np.uint8), "RGBA").save(OUT / "leaves.png", optimize=True)


foam()
splash()
leaves()
for file in sorted(OUT.glob("*.png")):
    print(file.name, Image.open(file).size, file.stat().st_size // 1024, "KB")
