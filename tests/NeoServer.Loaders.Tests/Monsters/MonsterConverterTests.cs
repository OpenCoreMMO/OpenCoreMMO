using System.Xml.Linq;
using FluentAssertions;
using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures;
using NeoServer.Domain.Creatures.Conditions.Enums;
using NeoServer.Domain.Creatures.Monster;
using NeoServer.Domain.Items;
using NeoServer.Domain.Spells;
using NeoServer.Domain.Spells.Entities;
using NeoServer.Loaders.Monsters;
using NeoServer.Loaders.Monsters.Converters;
using Xunit;

namespace NeoServer.Loaders.Tests.Monsters;

public class MonsterConverterTests
{
    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Monster_ignores_the_spawn_block_only_when_its_file_turns_the_flag_on(int flagValue,
        bool ignoresSpawnBlock)
    {
        var monster = Convert($"""<flags><flag ignorespawnblock="{flagValue}" /></flags>""");

        monster.HasFlag(CreatureFlagAttribute.IgnoreSpawnBlock).Should().Be(ignoresSpawnBlock);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_keeps_the_base_experience_from_its_file_because_rates_apply_when_players_earn_it()
    {
        var monster = Convert(string.Empty);

        monster.Experience.Should().Be(5);
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData("0x1A", 26)]
    [InlineData("010", 8)]
    [InlineData(" 12abc", 12)]
    [InlineData("none", 0)]
    public void Monster_file_numbers_are_read_up_to_the_first_character_that_does_not_belong(string text,
        int expected)
    {
        var monster = Convert($"""<targetchange interval="{text}" chance="10" />""");

        monster.TargetChance.Interval.Should().Be((ushort)expected);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_melee_damage_comes_from_its_skill_and_attack()
    {
        var monster = Convert("""<attacks><attack name="melee" skill="40" attack="100" /></attacks>""");

        monster.Attacks.Should().ContainSingle().Which.CombatParameter.MaxDamage.Should().Be(250);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_melee_condition_has_damage_apart_from_the_hit()
    {
        var monster = Convert("""<attacks><attack name="melee" min="0" max="-300" fire="200" /></attacks>""");

        var parameter = monster.Attacks.Should().ContainSingle().Subject.CombatParameter;
        parameter.MaxDamage.Should().Be(300);
        parameter.Condition.Type.Should().Be(ConditionType.Burning);
        parameter.Condition.MaxDamage.Should().Be(200);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Monster_attack_without_a_range_reaches_as_far_as_monsters_see()
    {
        var monster = Convert("""<attacks><attack name="fire" chance="10" min="-1" max="-2" /></attacks>""");

        monster.Attacks.Should().ContainSingle().Which.CombatParameter.Range.Should().Be(11);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Monster_attack_without_an_area_effect_leaves_the_hit_to_show_its_damage_type()
    {
        var monster = Convert("""<attacks><attack name="fire" chance="10" min="-1" max="-2" /></attacks>""");

        monster.Attacks.Should().ContainSingle().Which.CombatParameter.Effect.Should().Be(EffectT.None);
    }

    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Monster_circle_attack_is_centred_on_the_target_only_when_it_asks_for_one(int target,
        bool needsTarget)
    {
        var monster = Convert(
            $"""<attacks><attack name="fire" chance="10" radius="3" target="{target}" min="-1" max="-2" /></attacks>""");

        monster.Attacks.Should().ContainSingle().Which.NeedTarget.Should().Be(needsTarget);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_casts_the_registered_spell_named_like_its_attack()
    {
        var spellListManager = new SpellListManager();
        spellListManager.Add("exura", new HealSpell(new MinMax(1, 2), EffectT.GlitterBlue));

        var monster = Convert("""<attacks><attack name="Healing" chance="10" /></attacks>""",
            spellListManager: spellListManager);

        monster.Attacks.Should().ContainSingle().Which.Spell.Should().NotBeNull();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_speed_attack_paralyzes_with_the_speed_change_from_its_file()
    {
        var monster = Convert(
            """<attacks><attack name="speed" chance="10" speedchange="-600" duration="5000" /></attacks>""");

        var condition = monster.Attacks.Should().ContainSingle().Subject.CombatParameter.Condition;
        condition.Type.Should().Be(ConditionType.Paralyze);
        condition.Duration.Should().Be(5000);
        condition.Value.Should().Be(new SpeedChange(-600, 0));
    }

    [Fact]
    [Trait("Category", "ErrorCondition")]
    public void Monster_attack_the_server_cannot_do_is_left_out_and_reported()
    {
        var context = CreateContext();

        var monster = Convert("""<attacks><attack name="fire" chance="10" ring="3" /></attacks>""", context);

        monster.Attacks.Should().BeEmpty();
        context.UnsupportedFeatures.Should().ContainKey("ring shaped areas");
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_resists_melee_hits_as_it_resists_physical_damage()
    {
        var monster = Convert("""<elements><element physicalPercent="25" /></elements>""");

        monster.ElementResistance[DamageType.Physical].Should().Be(25);
        monster.ElementResistance[DamageType.Melee].Should().Be(25);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_immunities_can_be_written_by_name_or_as_attributes()
    {
        var monster = Convert(
            """<immunities><immunity name="fire" /><immunity ice="1" /><immunity death="0" /></immunities>""");

        ((Immunity)monster.Immunities).Should().Be(Immunity.Fire | Immunity.Ice);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_drops_loot_listed_by_id_or_by_name_including_what_containers_hold()
    {
        var context = CreateContext(CreateItemType(2148, "gold coin"), CreateItemType(2696, "cheese"),
            CreateItemType(1987, "bag", ItemGroup.Container));

        var monster = Convert("""
                              <loot>
                                  <item name="Gold Coin" countmax="301" chance="1000" />
                                  <item id="1987">
                                      <inside><item id="2696" /></inside>
                                  </item>
                              </loot>
                              """, context);

        monster.Loot.Items.Should().HaveCount(2);
        monster.Loot.Items[0].ItemType.ServerId.Should().Be(2148);
        monster.Loot.Items[0].Amount.Should().Be(301);
        monster.Loot.Items[0].Chance.Should().Be(1000);
        monster.Loot.Items[1].Items.Should().ContainSingle().Which.ItemType.ServerId.Should().Be(2696);
    }

    [Fact]
    [Trait("Category", "ErrorCondition")]
    public void Monster_loot_name_shared_by_several_items_is_reported_and_skipped()
    {
        var context = CreateContext(CreateItemType(1000, "key"), CreateItemType(1001, "key"));

        var monster = Convert("""<loot><item name="key" /></loot>""", context);

        monster.Loot.Items.Should().BeEmpty();
        context.Problems.Should().ContainSingle().Which.Problem.Should().Contain("matches 2 items");
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Monster_drops_the_ring_that_is_not_worn_when_its_worn_form_has_the_same_name()
    {
        var wornRing = CreateItemType(2203, "power ring");
        wornRing.Attributes.SetAttribute(ItemTypeAttribute.TransformDequipTo, 2166);
        var context = CreateContext(CreateItemType(2166, "power ring"), wornRing);

        var monster = Convert("""<loot><item name="power ring" /></loot>""", context);

        monster.Loot.Items.Should().ContainSingle().Which.ItemType.ServerId.Should().Be(2166);
        context.Problems.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Monster_never_yells_when_its_voices_have_no_interval()
    {
        var monster = Convert("""<voices chance="100"><voice sentence="Meep!" /></voices>""");

        monster.VoiceConfig.Chance.Should().Be(0);
    }

    [Fact]
    [Trait("Category", "ErrorCondition")]
    public void Monster_summon_that_is_not_listed_is_reported_and_skipped()
    {
        var context = CreateContext();

        var monster = Convert("""
                              <summons maxSummons="2">
                                  <summon name="Rat" />
                                  <summon name="Dragon Cub" />
                              </summons>
                              """, context);

        monster.Summons.Should().ContainSingle().Which.Name.Should().Be("Rat");
        context.Problems.Should().ContainSingle().Which.Problem.Should().Contain("Dragon Cub");
    }

    [Fact]
    [Trait("Category", "ErrorCondition")]
    public void Monster_corpse_that_is_not_a_known_item_is_reported()
    {
        var context = CreateContext();

        Convert("", context, look: """<look type="21" corpse="20323" />""");

        context.Problems.Should().ContainSingle().Which.Problem.Should().Contain("20323");
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_keeps_a_corpse_that_is_a_known_item()
    {
        var context = CreateContext(CreateItemType(5964, "dead rat", ItemGroup.Container));

        var monster = Convert("", context, look: """<look type="21" corpse="5964" />""");

        monster.Look[LookType.Corpse].Should().Be(5964);
        context.Problems.Should().BeEmpty();
    }

    private static IMonsterType Convert(string content, MonsterLoadContext context = null,
        SpellListManager spellListManager = null, string look = """<look type="21" />""")
    {
        spellListManager ??= new SpellListManager();

        var converter = new MonsterConverter(new MonsterAttackConverter(spellListManager),
            new MonsterDefenseConverter(spellListManager), new MonsterTypeStore());

        var element = XElement.Parse($"""
                                      <monster name="Rat" experience="5">
                                          <health now="20" max="20" />
                                          {look}
                                          {content}
                                      </monster>
                                      """);

        return converter.Convert(element, context ?? CreateContext());
    }

    private static MonsterLoadContext CreateContext(params ItemType[] itemTypes)
    {
        var itemTypeStore = new ItemTypeStore();
        foreach (var itemType in itemTypes)
        {
            itemTypeStore.AddOrUpdate(itemType.ServerId, itemType);
        }

        return new MonsterLoadContext(["Rat"], itemTypeStore) { CurrentMonster = "Rat" };
    }

    private static ItemType CreateItemType(ushort id, string name, ItemGroup group = ItemGroup.None)
    {
        var itemType = new ItemType();
        itemType.SetId(id);
        itemType.SetName(name);
        itemType.SetGroup((byte)group);

        return itemType;
    }
}
