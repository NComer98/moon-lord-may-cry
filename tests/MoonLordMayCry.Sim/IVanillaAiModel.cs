#nullable enable

namespace MoonLordMayCry.Sim;

public interface IVanillaAiModel
{
    void StepAi(SimBody body, SimWorld world);
}
