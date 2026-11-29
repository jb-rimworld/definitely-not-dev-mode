# Settings of the area WorldRules (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.worldrules<Name>" (nrow / nb set the key).
section('worldrules', 'WorldRulesModule', 'World rules',
        'Global factors without any building: work, yields, research, learning, damage, healing, needs, mood, raids and prices. Each one goes both ways, so the game gets easier or harder.',
        'Weltregeln', 'Globale Faktoren ganz ohne Gebäude: Arbeit, Erträge, Forschung, Lernen, Schaden, Heilung, Bedürfnisse, Stimmung, Raids und Preise. Jeder geht in beide Richtungen, das Spiel wird also leichter oder schwerer.',
        'Things/DNDM/WorldRules/AreaIcon', off=True, group='rules')
