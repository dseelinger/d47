"""Hand-kept hull sets that `gen-elite-specs.py` reads."""

# Hull symbols as the journal writes them, sold for ARX only. Remove a symbol when the hull
# reaches the shipyard for credits.
ARX_EARLY_ACCESS: set[str] = {"anacondamkii", "mediumsmuggler01"}

# Manufacturers for hulls coriolis-data does not carry, keyed by journal symbol. coriolis-data
# wins where it has one.
MANUFACTURERS: dict[str, str] = {
    "anacondamkii": "Faulcon DeLacy",
    "corsair": "Gutamaya",
    "explorer_nx": "Zorgon Peterson",
    "mediumsmuggler01": "Faulcon DeLacy",
    "mediumtransport01": "Zorgon Peterson",
    "smallcombat01_nx": "Core Dynamics",
}
