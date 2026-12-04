using System;
using System.Collections.Generic;

namespace Skywatch.Compatibility.Mods.Astrogator
{
    /// <summary>
    /// Astrogator lists a transfer to every planet and moon around the current body, by name, with its departure time
    /// and delta-v. This integration removes the rows of bodies Skywatch hides. See <see cref="AstrogatorTransfers"/>.
    /// </summary>
    internal sealed class AstrogatorIntegration : Integration
    {
        public override string ModName => "Astrogator";

        protected override string[] AssemblyNames => new[] { "Astrogator" };

        protected override void Resolve()
        {
            Part(ModName, () =>
            {
                var model = Reflect.Type("Astrogator.AstrogationModel");
                var transfer = Reflect.Type("Astrogator.TransferModel");
                var create = Reflect.Method(model, "CreateTransfers", new[] { typeof(ITargetable) });
                AstrogatorTransfers.Bind(Reflect.Property(model, "transfers"), Reflect.Property(transfer, "destination"));
                return new List<PatchSpec>
                {
                    new PatchSpec(create, postfix: Reflect.Own(typeof(AstrogatorTransfers), "Postfix")),
                };
            });
        }
    }
}
