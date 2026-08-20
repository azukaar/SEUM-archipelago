from typing import NamedTuple

from BaseClasses import Item, ItemClassification

from .Data import LEVELS

# Base ID for all item codes of this world. Must not collide with other games.
ITEM_CODE_BASE = 3_600_000


class SeumItem(Item):
    game = "SEUM Speedrunners from Hell"


class ItemData(NamedTuple):
    code: int
    classification: ItemClassification


# The first level (position 1) is always available, so only the rest need an unlock item.
item_table = {
    f"{name} Unlock": ItemData(ITEM_CODE_BASE + position, ItemClassification.progression)
    for position, (game_index, name) in enumerate(LEVELS, start=1)
    if position > 1
}
# Filler to balance the pool against the extra checks (beers, peaks, medals).
# create_items adds as many copies of these as there are locations to fill.
item_table["Pile of Skulls"] = ItemData(ITEM_CODE_BASE + 1000, ItemClassification.filler)
item_table["Warm Beer"] = ItemData(ITEM_CODE_BASE + 1001, ItemClassification.filler)
item_table["Bacon Strip"] = ItemData(ITEM_CODE_BASE + 1002, ItemClassification.filler)
item_table["Broken Hourglass"] = ItemData(ITEM_CODE_BASE + 1003, ItemClassification.filler)

FILLER_ITEMS = ["Pile of Skulls", "Warm Beer", "Bacon Strip", "Broken Hourglass"]
