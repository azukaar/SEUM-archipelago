"""Static level data extracted from the game (LevelMetadata.init / LevelSelector.levelMapping).

LEVELS lists every campaign level in level-select order: 8 floors of 11 slots
(9 normal, 1 boss, 1 taunt) plus the 3 final-floor levels.
"""

from typing import NamedTuple

# (game_index, display_name) pairs, in Archipelago level order (position = index + 1).
LEVELS = [
    (61, 'F1-1 Labyrinth'),
    (66, 'F1-2 Follow Me'),
    (65, 'F1-3 Firestarter'),
    (68, 'F1-4 Trampoline'),
    (41, 'F1-5 Fall Through'),
    (64, 'F1-6 Gravity Swapper'),
    (71, 'F1-7 Meat Factory'),
    (31, 'F1-8 Serpent'),
    (122, 'F1-9 Plumbing'),
    (27, 'F1-Boss Charge!!!'),
    (9, 'F1-Taunt Gunslinger'),
    (73, 'F2-1 Swingers'),
    (67, 'F2-2 Prison Escape'),
    (63, 'F2-3 Jumping Jacks'),
    (121, 'F2-4 Blink'),
    (42, 'F2-5 Make Way'),
    (94, 'F2-6 Peekaboo'),
    (37, 'F2-7 Quidditch'),
    (76, 'F2-8 Saw Mill'),
    (10, 'F2-9 Backdoor'),
    (151, 'F2-Boss Faster Than Death'),
    (35, 'F2-Taunt Barricade'),
    (38, 'F3-1 The Tube'),
    (6, 'F3-2 The Wall'),
    (24, 'F3-3 Centrifuge'),
    (47, 'F3-4 Babel'),
    (11, 'F3-5 Too Far'),
    (57, 'F3-6 Hole in the Wall'),
    (5, 'F3-7 Over the Top'),
    (69, 'F3-8 Flappier Bird'),
    (107, 'F3-9 Dive'),
    (126, 'F3-Boss Pyramid'),
    (49, 'F3-Taunt Memory'),
    (174, 'F4-1 The Long Road'),
    (50, 'F4-2 Fuse'),
    (103, 'F4-3 One Way Ticket'),
    (140, 'F4-4 Caterpillar'),
    (72, 'F4-5 Far-fetched'),
    (54, 'F4-6 Parachute'),
    (79, 'F4-7 Fan'),
    (102, 'F4-8 Split'),
    (114, 'F4-9 In Between'),
    (145, 'F4-Boss Locksmith'),
    (25, 'F4-Taunt Assembly'),
    (142, 'F5-1 Lab Rat'),
    (150, 'F5-2 Playground'),
    (154, 'F5-3 High Power'),
    (12, 'F5-4 Going Under'),
    (78, 'F5-5 Faaaaaaal'),
    (30, 'F5-6 Bouncy Ball'),
    (153, 'F5-7 Gutenberg'),
    (33, 'F5-8 Comb'),
    (29, 'F5-9 Birdies'),
    (113, 'F5-Boss Heist'),
    (120, 'F5-Taunt Make A Wish'),
    (74, 'F6-1 Under Construction'),
    (170, 'F6-2 Circles'),
    (117, 'F6-3 Dominoes'),
    (172, 'F6-4 Bungee Jump'),
    (162, 'F6-5 Flytrap'),
    (98, 'F6-6 Devils Pass'),
    (159, 'F6-7 Firewall'),
    (158, 'F6-8 Death From Above'),
    (173, 'F6-9 Changed My Mind'),
    (36, 'F6-Boss Set Sails'),
    (160, 'F6-Taunt Poo'),
    (52, 'F7-1 Sticky walls'),
    (156, 'F7-2 Bouncer'),
    (55, 'F7-3 Wall Jump'),
    (132, 'F7-4 Disco'),
    (133, 'F7-5 Hill'),
    (53, 'F7-6 Spider'),
    (129, 'F7-7 The Walk'),
    (43, 'F7-8 Mine Field'),
    (144, 'F7-9 Choice'),
    (58, 'F7-Boss Lamb on the Spit'),
    (130, 'F7-Taunt Reload'),
    (115, 'F8-1 Dancing'),
    (48, 'F8-2 Horse Race'),
    (44, 'F8-3 Catch Me If You Can'),
    (23, 'F8-4 Extra Mile'),
    (135, 'F8-5 Leviathan'),
    (155, 'F8-6 Jump Of Death'),
    (39, 'F8-7 Stuntman'),
    (116, 'F8-8 Out Of Reach'),
    (106, 'F8-9 Sleigh'),
    (112, 'F8-Boss Broadsword'),
    (104, 'F8-Taunt Firecraft'),
    (90, 'F9-1 S(A)TAN'),
    (136, 'F9-2 Beer Heaven'),
    (137, 'F9-3 Toilette'),
]

# The final boss level; beating it wins the seed.
GOAL_LEVEL_NAME = 'F9-1 S(A)TAN'
GOAL_GAME_INDEX = 90

# Campaign levels containing a hidden peak flag (MainMenu.peakLocations,
# minus the 4 entries that point at non-campaign helliku/EP levels).
PEAK_GAME_INDICES = frozenset(
    [11, 12, 52, 53, 55, 67, 94, 106, 112, 113, 114, 121, 151, 154, 159, 162]
)


class LevelInfo(NamedTuple):
    game_index: int
    name: str
    zone: int  # 0-based floor number
    kind: str  # "normal", "boss" or "taunt"


def _classify_levels():
    infos = []
    for i, (game_index, name) in enumerate(LEVELS):
        if i < 88:  # 8 full floors of 11 slots
            zone, slot = divmod(i, 11)
            kind = "boss" if slot == 9 else "taunt" if slot == 10 else "normal"
        else:  # final floor: 3 normal levels
            zone, kind = 8, "normal"
        infos.append(LevelInfo(game_index, name, zone, kind))
    return infos


LEVEL_INFO = _classify_levels()
