# Models, textures and pictures

[Bahasa Indonesia](../id/aset.md) · [Back to the README](../../README.md)

Everything the game shows can be made again from scripts and a few source pictures.

## Models

About a hundred models, built by Python scripts that run inside Blender 5:

| Script | Makes |
|---|---|
| `tools/blender/build_characters.py`, `iww_skins.py` | the man and the woman, each full and light, with one skeleton |
| `tools/blender/build_animals.py` | crocodile, orangutan, shark, manta ray |
| `tools/blender/build_craft.py` | boards, rafts, kayaks, canoe, paddles |
| `tools/blender/build_props.py` | trees, rocks, houses, boats, the other animals, rubbish |
| `tools/blender/iww_common.py` | shared: palette, shapes, baked shade, export |

Start with an empty file: **the scripts clear the open scene first.** In Blender's Python console:

```python
import sys; sys.path.insert(0, r"<this repository>\tools\blender")
import iww_common, build_props
build_props.build(r"<this repository>\assets\models")
```

**People and those four animals begin as a sculpture** made by Rodin from a description (`tools/blender/generated`). The scripts
reduce it to a few thousand triangles, remove what the clothes hide, give people the skeleton, hands and equipment, and
write the skin as `assets/textures/person_*.png` and `animal_*.png`. `person_*_mask.png` says where the dyed cloth is, so
players can still choose its colour.

**One material for everything else.** A vertex has no picture coordinates in the usual sense. `u` picks a column of the palette
and `v` is the shade baked at that place. The game builds the palette texture from `assets/models/palette.json`, so
a vest or a hull is recoloured by changing one column. If you add a colour, export the models that use it *and*
`palette.json`.

**Leaves are cards** cut from `leaves.png`; for those, `u` and `v` also carry the sprite and the height in the plant, which
the wind needs.

**Characters stand in a T-pose** and have no clips. The game poses them; see [architecture.md](architecture.md).

![Choosing a character](../images/character.jpg)

## Textures

```bash
python tools/textures/build_textures.py    # needs Pillow, numpy, scipy
```

| Result | Is |
|---|---|
| `foam.png` | how long foam survives at each place; repeats without an edge |
| `splash.png` | sixteen splashes: bursts, fans, mist |
| `leaves.png` | four sprays: broad, small, fern, vine |
| `person_*.png`, `animal_*.png` | skins, written by the Blender scripts above |

Ripples and the caustics under water come from `WaterDetail` in Three.Net. It computes them at start-up.

## Pictures

`assets/art` holds the title picture, the road signs and shop fronts, the icon and one card for each arena. The cards are
real screenshots taken with `tools/IndoWildWater.Shots` at 1200x560; take them again when the look changes.

`docs/reference` holds the generated pictures that served as a goal for the sea, the rivers and the crews. They are not
screenshots and the game does not load them. `docs/marketing` holds the pictures for social media, with captions.

## Where things come from

| | |
|---|---|
| Models | made for this game, scripted in Blender; people, crocodile, orangutan, shark and manta ray start from Rodin sculptures |
| Title picture, signs, icon, reference pictures, texture sources | generated with GPT Image through the Rodin MCP server |
| Sound and music | computed by the game |
| Fonts | [Unbounded](https://fonts.google.com/specimen/Unbounded), [Plus Jakarta Sans](https://fonts.google.com/specimen/Plus+Jakarta+Sans), SIL Open Font License; the licences lie next to the fonts |
