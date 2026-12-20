// World layer. The map: terrain, obstacle and relief generators (later the ice field, deposits and orbital hints), ported from the old game.
// Rules: ARCHITECTURE.md. Pure functions of (seed, data/world.json), baked once when a colony is made or loaded; nothing per tick, no state
// that changes, nothing saved but the seed. References Data only.
namespace MarsColony.World;
