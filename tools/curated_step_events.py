"""Hand-kept lists the step-event table generator reads.

`gen-step-events.py` exits, naming the field, when a whitelisted string field has no values
from any of its sources.
"""

import re

# Events the game writes and nobody performs.
SNAPSHOT_EVENTS = {
    "Fileheader", "LoadGame", "Commander", "Materials", "Cargo", "Statistics", "Market",
    "Outfitting", "Shipyard", "StoredModules", "StoredShips", "Missions", "Music", "Progress",
    "Rank", "Reputation", "NavRoute", "Friends", "Powerplay", "Shutdown", "Loadout",
    "SquadronStartup", "CarrierStats", "ShipLocker", "Backpack", "ModuleInfo", "Location",
}

# Events a story cannot ask for: ones the game does not write now, and ones that are not the Commander's to perform.
UNASKABLE_EVENTS = {
    # Written only before Powerplay 2.0.
    "PowerplaySalary", "PowerplayFastTrack", "PowerplayDefect",
    # Material storage is capped per material, so there is no reason to discard.
    "MaterialDiscarded",
    # Needs a lost ship the Commander cannot pay for.
    "SellShipOnRebuy",
    # A hired crew member's rank; hired crew has no ActivityGate.
    "NpcCrewRank",
    # Needs a new Commander.
    "NewCommander",
}

# Events whose prerequisite (owning a fleet carrier, being in a squadron) has no ActivityGate.
NOT_DRAWABLE = re.compile(r"^(Carrier|Squadron)|Squadron")

# String fields whose values are names Frontier defines: types, classes, categories, symbols.
# Never a commander, carrier, ship, squadron, station, settlement, system or faction name, and
# never free text. "Event.Field".
WHITELIST = [
    "Docked.StationType",
    "Scan.PlanetClass",
    "Scan.StarType",
    "ScanOrganic.Genus",
    "ScanOrganic.Species",
    "ScanOrganic.ScanType",
    "StartJump.StarClass",
    "StartJump.JumpType",
    "MaterialCollected.Category",
    "MaterialCollected.Name",
    "CommitCrime.CrimeType",
    "USSDrop.USSType",
    "LaunchSRV.SRVType",
    "EngineerCraft.BlueprintName",
    "Synthesis.Name",
    "CodexEntry.Category",
    "CodexEntry.SubCategory",
    "MarketSell.Type",
    "MarketBuy.Type",
    "MiningRefined.Type",
    "CollectItems.Type",
    "CollectItems.Name",
]

# A committed Knowledge table column that already names a whitelisted field's values:
# "Event.Field" -> (file, column, lower-case the value, only rows whose column equals a value).
KNOWLEDGE_COLUMNS = {
    "MaterialCollected.Name": ("Materials.tsv", "symbol", False, ("ledger", "material")),
}

# Fields the schema declares and Elite never writes on that event: "Event.Field".
NOT_WRITTEN = {
    "Interdiction.Submitted",
}

# Values a step may test and a story does not draw: "Event.Field" -> values.
UNASKABLE_VALUES = {
    # Security finds a wanted passenger in a scan; the Commander cannot do it at will.
    "CommitCrime.CrimeType": {"passengerWanted"},
}

# Descriptions used in place of the schema's.
DESCRIPTIONS = {
    "EscapeInterdiction": "When written: another ship tried to interdict the Commander, and the Commander "
                          "escaped and stayed in supercruise",
    "Interdicted": "When written: another ship interdicted the Commander and pulled them out of supercruise; "
                   "Submitted is true when the Commander submitted and false when they resisted and lost",
    "Interdiction": "When written: the Commander interdicted another ship; Success is true when that ship "
                    "was pulled out of supercruise and false when it escaped",
}

# Gates a drawn step needs: ActivityGate names, comma separated.
NEEDS = {
    "LaunchSRV": "BuggyBay",
    "DockSRV": "BuggyBay",
    "SRVDestroyed": "BuggyBay",
    "ScanOrganic": "Odyssey",
    "SellOrganicData": "Odyssey",
    "CodexEntry": "SurfaceScanner",
    "MiningRefined": "MiningKit",
    "ProspectedAsteroid": "MiningKit",
    "AsteroidCracked": "MiningKit",
    "LaunchDrone": "MiningKit",
    "CollectCargo": "Cargo",
    "MarketSell": "Cargo",
    "MarketBuy": "Cargo",
    "EjectCargo": "Cargo",
    "CargoDepot": "Cargo",
    "BackpackChange": "Odyssey",
    "BookDropship": "Odyssey",
    "BookTaxi": "Odyssey",
    "BuyMicroResources": "Odyssey",
    "BuySuit": "Odyssey",
    "BuyWeapon": "Odyssey",
    "CancelDropship": "Odyssey",
    "CancelTaxi": "Odyssey",
    "CreateSuitLoadout": "Odyssey",
    "DeleteSuitLoadout": "Odyssey",
    "DeliverPowerMicroResources": "Odyssey",
    "DropItems": "Odyssey",
    "DropshipDeploy": "Odyssey",
    "FCMaterials": "Odyssey",
    "LoadoutEquipModule": "Odyssey",
    "LoadoutRemoveModule": "Odyssey",
    "RenameSuitLoadout": "Odyssey",
    "RequestPowerMicroResources": "Odyssey",
    "Resupply": "Odyssey",
    "SellMicroResources": "Odyssey",
    "SellSuit": "Odyssey",
    "SellWeapon": "Odyssey",
    "ShipLockerMaterials": "Odyssey",
    "SwitchSuitLoadout": "Odyssey",
    "TradeMicroResources": "Odyssey",
    "TransferMicroResources": "Odyssey",
    "UpgradeSuit": "Odyssey",
    "UpgradeWeapon": "Odyssey",
    "CollectItems": "Odyssey",
    "Disembark": "Odyssey",
    "Embark": "Odyssey",
    "SuitLoadout": "Odyssey",
    "UseConsumable": "Odyssey",
    "ShipTargeted": "Danger",
    "Interdicted": "Danger",
    "UnderAttack": "Danger",
    "Bounty": "Danger",
    "FactionKillBond": "Danger",
    "ShieldState": "Danger",
    "HullDamage": "Danger",
    "ShotsFired": "SoldierDanger",
    "Died": "Danger",
}

# Career an event belongs to; empty when it belongs to none.
CAREERS = {
    "Bounty": "Combat",
    "FactionKillBond": "Combat",
    "CapShipBond": "Combat",
    "Interdicted": "Combat",
    "MarketSell": "Trading",
    "MarketBuy": "Trading",
    "CollectCargo": "Trading",
    "MiningRefined": "Mining",
    "ProspectedAsteroid": "Mining",
    "AsteroidCracked": "Mining",
    "Scan": "Exploration",
    "FSSDiscoveryScan": "Exploration",
    "FSSAllBodiesFound": "Exploration",
    "SAAScanComplete": "Exploration",
    "MultiSellExplorationData": "Exploration",
    "SellExplorationData": "Exploration",
    "CodexEntry": "Exploration",
    "ScanOrganic": "Exobiology",
    "SellOrganicData": "Exobiology",
    "SearchAndRescue": "SearchAndRescue",
    "RescueShip": "SearchAndRescue",
    "CommitCrime": "Crime",
}

# Tool names a story may draw as a step.
DRAWABLE_TOOLS = {"add_log_entry", "bookmark_destination"}

# Checklist groups a story may draw as a step. None yet.
DRAWABLE_GROUPS: set[str] = set()

# Checklist groups d47 writes lines into that add_to_checklist does not take.
UNNAMED_GROUPS = {"planned ship"}

TOOL_RUN_DESCRIPTION = "A tool of the assistant ran for the Commander."
CHECKLIST_DESCRIPTION = "A line was added to a checklist."
