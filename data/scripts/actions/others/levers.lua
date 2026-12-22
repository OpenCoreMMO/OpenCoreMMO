local lever = Action()

function lever.onUse(player, item, fromPosition, target, toPosition, isHotkey)
	item:transform(item.itemid == 1945 and 1946 or 1945)
	return true
end

lever:id(1945, 1946)
lever:register()
