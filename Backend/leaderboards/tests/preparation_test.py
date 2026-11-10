"""Offline production preflight. These tests never authenticate or contact UGS."""
import importlib.util
import json
from pathlib import Path
import sys
import unittest
from datetime import datetime, timezone, timedelta
from unittest.mock import patch
TOOLS=Path(__file__).resolve().parents[1]/'tools'
sys.path.insert(0,str(TOOLS))
import deploy
class ProductionPreparation(unittest.TestCase):
    def test_plan_cannot_access_credentials_or_network(self):
        with patch.object(deploy,'request',side_effect=AssertionError('network prohibited')):
            plan=deploy.plan('production')
        self.assertFalse(plan['cloudMutation'])
        self.assertFalse(plan['configuration']['publicEnabled'])
        self.assertFalse(plan['configuration']['verificationEnabled'])
        self.assertIn('server_artifact_not_built',plan['blockers'])
    def test_environment_is_explicit(self):
        with self.assertRaises(ValueError):deploy.configuration('prod')
        dev,prod=deploy.configuration(),deploy.configuration('production')
        self.assertNotEqual(dev['environmentId'],prod['environmentId'])
        self.assertNotEqual(dev['weekly']['leaderboardId'],prod['weekly']['leaderboardId'])
        self.assertEqual(dev['physicsVersion'],prod['physicsVersion'])
    def test_production_apply_needs_exact_target_confirmation(self):
        with patch.object(deploy,'request',side_effect=AssertionError('network prohibited')):
            with self.assertRaises(ValueError):deploy.apply('production','yes')
    def test_utc_week_boundary(self):
        # Shanghai Monday 07:59 and 08:00 map to different UTC leaderboard weeks.
        zone=timezone(timedelta(hours=8))
        before=deploy.configuration(now=datetime(2026,11,2,7,59,tzinfo=zone))
        after=deploy.configuration(now=datetime(2026,11,2,8,0,tzinfo=zone))
        self.assertTrue(before['weekly']['id'].endswith('20261026'))
        self.assertTrue(after['weekly']['id'].endswith('20261102'))
        self.assertEqual(before['allTime']['id'],after['allTime']['id'])
    def test_environment_hash_and_policy(self):
        prod=deploy.configuration('production')
        self.assertIn(':world:',prod['environmentHash'])
        statements=deploy.policy()['statements']
        self.assertTrue(any(s['Resource']=='urn:ugs:leaderboards:/**' and s['Effect']=='Deny' for s in statements))
        self.assertTrue(any('HeightVerification' in s['Resource'] for s in statements))
    def test_local_snapshot_matches_runtime_inputs(self):
        generated=deploy.configuration()
        snapshot=json.loads((deploy.ROOT/'Backend/leaderboards/development.json').read_text())
        for key in ['physicsVersion','catalogHash','rulesHash','environmentHash']:
            self.assertEqual(snapshot[key],generated[key],key)
        self.assertEqual(snapshot['parts'],generated['parts'])
        self.assertTrue(generated['weekly']['rulesVersion'].startswith('p'+str(generated['physicsVersion'])+'-'))
if __name__=='__main__':unittest.main()
