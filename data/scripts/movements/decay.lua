local grassPitfall = MoveEvent()

-- Some grass gives way under a player: it turns into a visible pitfall and grows back later.
function grassPitfall.onStepIn(creature, item, position, fromPosition)
	if not creature:isPlayer() or creature:isInGhostMode() then
		return true
	end

	item:transform(item.itemid + 1)
	item:decay()
	return true
end

grassPitfall:type("StepIn")
grassPitfall:id(293)
grassPitfall:register()