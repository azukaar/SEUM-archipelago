from BaseClasses import Entrance, ItemClassification, Region, Tutorial
from worlds.AutoWorld import WebWorld, World

from .Data import GOAL_GAME_INDEX, GOAL_LEVEL_NAME, LEVELS, PEAK_GAME_INDICES
from .Items import FILLER_ITEMS, ITEM_CODE_BASE, SeumItem, item_table
from .Locations import LOCATION_CODE_BASE, SeumLocation, enabled_locations, location_table
from .Options import SeumOptions
from .Rules import set_rules


class SeumWebWorld(WebWorld):
    theme = "dirt"
    tutorials = [
        Tutorial(
            "Multiworld Setup Guide",
            "A guide to playing SEUM: Speedrunners from Hell with Archipelago.",
            "English",
            "setup_en.md",
            "setup/en",
            ["azukaar"],
        )
    ]


class SeumWorld(World):
    """
    SEUM: Speedrunners from Hell is a first-person speedrunning platformer in which
    Marty blasts his way through the floors of Hell to get his soul back.
    Every level unlock is an item and every completed level is a check.
    Beat F9-1 S(A)TAN, the final boss, to win.
    """

    game = "SEUM Speedrunners from Hell"
    options_dataclass = SeumOptions
    web = SeumWebWorld()
    required_client_version = (0, 5, 0)

    item_name_to_id = {name: data.code for name, data in item_table.items()}
    location_name_to_id = location_table

    def create_regions(self) -> None:
        menu = Region("Menu", self.player, self.multiworld)
        hell = Region("Hell", self.player, self.multiworld)
        self.enabled_location_table = enabled_locations(
            bool(self.options.beer_check), bool(self.options.gold_check)
        )
        hell.add_locations(self.enabled_location_table, SeumLocation)

        # The goal is a separate event location, so every level stays a real check.
        # Event locations have no address and hold a locked "Victory" item.
        goal = SeumLocation(self.player, "Goal", None, hell)
        goal.place_locked_item(SeumItem("Victory", ItemClassification.progression, None, self.player))
        hell.locations.append(goal)

        entrance = Entrance(self.player, "Enter Hell", menu)
        menu.exits.append(entrance)
        entrance.connect(hell)

        self.multiworld.regions += [menu, hell]

    def create_items(self) -> None:
        self.multiworld.itempool += [self.create_item(name) for name in item_table]
        # Pad with filler so every location gets an item.
        filler_needed = len(self.enabled_location_table) - len(item_table)
        self.multiworld.itempool += [
            self.create_item(FILLER_ITEMS[i % len(FILLER_ITEMS)]) for i in range(filler_needed)
        ]

    def set_rules(self) -> None:
        set_rules(self)

    def create_item(self, name: str) -> SeumItem:
        item_data = item_table[name]
        return SeumItem(name, item_data.classification, item_data.code, self.player)

    def fill_slot_data(self):
        # The client mod uses this to map item/location codes back to game level indices.
        return {
            # game level index for each Archipelago level, in code order (position 1..91)
            "level_game_indices": [game_index for game_index, _ in LEVELS],
            "goal_game_index": GOAL_GAME_INDEX,
            "goal_location": GOAL_LEVEL_NAME,
            "item_code_base": ITEM_CODE_BASE,
            "location_code_base": LOCATION_CODE_BASE,
            "beer_check": bool(self.options.beer_check),
            "gold_check": bool(self.options.gold_check),
            "peak_game_indices": sorted(PEAK_GAME_INDICES),
        }
