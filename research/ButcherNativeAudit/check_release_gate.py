"""Research check for the host proof boundary, not a real authority or game integration."""
from dataclasses import dataclass
from enum import Enum
import unittest

class Origin(Enum):
    DEATH = 1
    SIMULATED_HIT = 2
    NATIVE_CONFIRMED_HARVEST = 3
    CONFIRMED_FRESH_SALVAGE = 4

@dataclass(frozen=True)
class Observation:
    origin: Origin
    host_verified: bool = False
    book_read: bool = False
    durable_bound_corpse: bool = False
    active_eligible_target: bool = False

@dataclass(frozen=True)
class Proof:
    live_host_event_verified: bool = False
    restart_identity_verified: bool = False
    production_inventory_atomic_verified: bool = False

@dataclass(frozen=True)
class Verdict:
    may_grant: bool = False
    missing_proofs: tuple = ()

def evaluate(event: Observation, event_proof: Proof) -> Verdict:
    if event.origin not in (Origin.NATIVE_CONFIRMED_HARVEST, Origin.CONFIRMED_FRESH_SALVAGE):
        return Verdict(False, ('not completed recovery',))
    if not (event.host_verified and event.book_read and event.durable_bound_corpse and event.active_eligible_target):
        return Verdict(False, ('untrusted or incomplete event',))
    absent=tuple(k for k,v in vars(event_proof).items() if not v)
    return Verdict(not absent, absent)

class ReviewTests(unittest.TestCase):
    def test_death_never_grants_even_with_all_proofs(self):
        self.assertFalse(evaluate(Observation(Origin.DEATH,True,True,True,True),Proof(True,True,True)).may_grant)
    def test_simulation_never_grants_even_with_all_proofs(self):
        self.assertFalse(evaluate(Observation(Origin.SIMULATED_HIT,True,True,True,True),Proof(True,True,True)).may_grant)
    def test_metadata_default_stays_disabled(self):
        for origin in (Origin.NATIVE_CONFIRMED_HARVEST,Origin.CONFIRMED_FRESH_SALVAGE):
            self.assertEqual(3,len(evaluate(Observation(origin,True,True,True,True),Proof()).missing_proofs))
    def test_nontransactional_backpack_denied(self):
        self.assertIn('production_inventory_atomic_verified',evaluate(
            Observation(Origin.NATIVE_CONFIRMED_HARVEST,True,True,True,True),Proof(True,True,False)).missing_proofs)
    def test_native_success_requires_each_distinct_proof(self):
        import itertools
        for origin,observed,proven in itertools.product(
            (Origin.NATIVE_CONFIRMED_HARVEST,Origin.CONFIRMED_FRESH_SALVAGE),
            itertools.product((False,True), repeat=4),itertools.product((False,True),repeat=3)):
            self.assertEqual(all(observed+proven),evaluate(Observation(origin,*observed),Proof(*proven)).may_grant)

if __name__=='__main__':unittest.main(verbosity=2)
