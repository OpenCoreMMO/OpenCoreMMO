---@type TalkAction
local talkAction = TalkAction("/m")

---@param player Player
---@param words string
---@param param string
function talkAction.onSay(player, words, param)
    if not player:isGod() then
        return true
    end

    --todo: implements player:getPosition()
    local position = player:getPosition()
    local monster = Game.createMonster(param, position)
    if monster then
        monster:getPosition():sendMagicEffect(CONST_ME_TELEPORT)
        position:sendMagicEffect(CONST_ME_MAGIC_RED)
    else
        player:sendCancelMessage("There is not enough room.")
        position:sendMagicEffect(CONST_ME_POFF)
    end
    return true
end

talkAction:separator(" ")
talkAction:register()
