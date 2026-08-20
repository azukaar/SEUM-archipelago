from worlds.generic.Rules import set_rule

from .Data import GOAL_LEVEL_NAME, LEVEL_INFO, PEAK_GAME_INDICES
from .Locations import (
    beer_location_name,
    gold_location_name,
    peak_location_name,
    silver_location_name,
)

# Vanilla gameplay gates boss doors behind 8 skulls and taunt doors behind 8
# taunts of the same floor. A skull is earned by beating a level's silver
# time, which is also the game's definition of completing a level — so the
# randomizer logic models both doors as "8 of the 9 normal levels of that
# floor are completable" (assuming the player can find the taunt in any level
# they can play). The client mod enforces the same combination: AP unlock +
# vanilla skull/taunt requirement.
ZONE_COMPLETIONS_REQUIRED = 8


def _has_zone_completions(state, zone: int, player: int) -> bool:
    return sum(
        1 for info in LEVEL_INFO
        if info.zone == zone and info.kind == "normal"
        and state.can_reach_location(silver_location_name(info.name), player)
    ) >= ZONE_COMPLETIONS_REQUIRED


def _location_names_for_level(world, info) -> list:
    """Every check tied to a level: silver, optional beer/gold, peak."""
    names = [silver_location_name(info.name)]
    if world.options.beer_check:
        names.append(beer_location_name(info.name))
    if world.options.gold_check:
        names.append(gold_location_name(info.name))
    if info.game_index in PEAK_GAME_INDICES:
        names.append(peak_location_name(info.name))
    return names


def set_rules(world) -> None:
    """Gate every level behind its unlock item; boss/taunt levels additionally
    require 8 completable normal levels of their floor. All checks of a level
    (silver, beer, gold, peak) share that level's access rule: you have to be
    able to enter the level to do anything in it."""
    player = world.player
    for position, info in enumerate(LEVEL_INFO, start=1):
        if position == 1:
            continue  # F1-1 Labyrinth is always available

        unlock_rule = lambda state, info=info: state.has(f"{info.name} Unlock", player)
        if info.kind in ("boss", "taunt"):
            rule = lambda state, info=info, unlock_rule=unlock_rule: (
                unlock_rule(state) and _has_zone_completions(state, info.zone, player)
            )
        else:
            rule = unlock_rule
        for location_name in _location_names_for_level(world, info):
            set_rule(world.get_location(location_name), rule)

    # The Goal event requires the final boss level to be unlocked.
    set_rule(
        world.get_location("Goal"),
        lambda state: state.has(f"{GOAL_LEVEL_NAME} Unlock", player),
    )
    # Grabbing the Victory event at the Goal wins the game.
    world.multiworld.completion_condition[player] = lambda state: state.has("Victory", player)
