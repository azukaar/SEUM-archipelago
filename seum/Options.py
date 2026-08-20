from dataclasses import dataclass

from Options import DefaultOnToggle, PerGameCommonOptions, Toggle


class BeerCheck(DefaultOnToggle):
    """Add a check per level for finding its hidden beer can."""

    internal_name = "beer_check"
    display_name = "Beer Checks"


class GoldCheck(Toggle):
    """Add a check per level for beating its gold (uber skull) time."""

    internal_name = "gold_check"
    display_name = "Gold Time Checks"


@dataclass
class SeumOptions(PerGameCommonOptions):
    beer_check: BeerCheck
    gold_check: GoldCheck
