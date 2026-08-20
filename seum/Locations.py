from BaseClasses import Location

from .Data import LEVELS, PEAK_GAME_INDICES

# Location codes live in their own namespace, reusing the same base is fine.
LOCATION_CODE_BASE = 3_600_000

# Per-check-type code offsets, added to the level's position (1..91).
BEER_OFFSET = 1000
GOLD_OFFSET = 2000
PEAK_OFFSET = 3000


class SeumLocation(Location):
    game = "SEUM Speedrunners from Hell"


def silver_location_name(level_name: str) -> str:
    return f"{level_name} Silver"


def beer_location_name(level_name: str) -> str:
    return f"{level_name} Beer"


def gold_location_name(level_name: str) -> str:
    return f"{level_name} Gold"


def peak_location_name(level_name: str) -> str:
    return f"{level_name} Peak"


# Every possible check. The game only counts a level as completed when its
# silver (normal skull) time is beaten — slower finishes get "TOO SLOW" and
# don't count — so the silver check is the base per-level check. On top of
# that: the hidden beer can (every level has one, per the game's AllBeers
# achievement), an optional gold (uber skull) time check, and the peak flag
# in the 16 levels that have one.
location_table = {}
for position, (game_index, name) in enumerate(LEVELS, start=1):
    location_table[silver_location_name(name)] = LOCATION_CODE_BASE + position
    location_table[beer_location_name(name)] = LOCATION_CODE_BASE + BEER_OFFSET + position
    location_table[gold_location_name(name)] = LOCATION_CODE_BASE + GOLD_OFFSET + position
    if game_index in PEAK_GAME_INDICES:
        location_table[peak_location_name(name)] = LOCATION_CODE_BASE + PEAK_OFFSET + position


def enabled_locations(beer_check: bool, gold_check: bool) -> dict:
    """The locations to spawn for the given options: silver and peak checks
    are always on, beer and gold checks are optional."""
    enabled = {}
    for position, (game_index, name) in enumerate(LEVELS, start=1):
        enabled[silver_location_name(name)] = location_table[silver_location_name(name)]
        if beer_check:
            enabled[beer_location_name(name)] = location_table[beer_location_name(name)]
        if gold_check:
            enabled[gold_location_name(name)] = location_table[gold_location_name(name)]
        peak = peak_location_name(name)
        if peak in location_table:
            enabled[peak] = location_table[peak]
    return enabled
