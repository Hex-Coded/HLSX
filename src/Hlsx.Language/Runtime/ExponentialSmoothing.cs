namespace Hlsx.Language.Runtime;

public static class ExponentialSmoothing
{
    public static float GetAlpha(float deltaTime, float rate, float maxDeltaTime = 0.25f)
    {
        if(float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f)
            return 0f;

        if(float.IsNaN(rate) || float.IsInfinity(rate) || rate <= 0f)
            return 0f;

        if(float.IsNaN(maxDeltaTime) || float.IsInfinity(maxDeltaTime) || maxDeltaTime <= 0f)
            maxDeltaTime = 0.25f;

        deltaTime = Math.Min(deltaTime, maxDeltaTime);

        float alpha = 1f - MathF.Exp(-rate * deltaTime);

        if(alpha <= 0f)
            return 0f;

        if(alpha >= 1f)
            return 1f;

        return alpha;
    }

    public static float Move(float current, float target, float deltaTime, float rate, float maxDeltaTime = 0.25f)
    {
        return MoveWithAlpha(current, target, GetAlpha(deltaTime, rate, maxDeltaTime));
    }

    public static float MoveAndSnap(float current, float target, float deltaTime, float rate, float settledThreshold, float maxDeltaTime = 0.25f)
    {
        return MoveWithAlphaAndSnap(current, target, GetAlpha(deltaTime, rate, maxDeltaTime), settledThreshold);
    }

    public static float MoveWithAlpha(float current, float target, float alpha)
    {
        if(float.IsNaN(alpha) || float.IsInfinity(alpha) || alpha <= 0f)
            return current;

        if(alpha >= 1f)
            return target;

        return current + ((target - current) * alpha);
    }

    public static float MoveWithAlphaAndSnap(float current, float target, float alpha, float settledThreshold)
    {
        float next = MoveWithAlpha(current, target, alpha);
        float threshold = Math.Max(0f, settledThreshold);

        return MathF.Abs(next - target) <= threshold ? target : next;
    }
}