using System;

internal static class StaminaMath
{
    public static float Target(float current,float limit,float request)
    {
        if (!float.IsFinite(current)||!float.IsFinite(limit)||!float.IsFinite(request)||
            current<0||limit<current||request<=0||request>BreathAfterKill.StaminaAmount) return current;
        double bounded=Math.Min((double)limit,(double)current+request);
        float result=(float)bounded;
        // A rounded float must never exceed the allowed delta even on an extreme modded cap.
        if ((double)result>bounded && result>0)
            result=BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(result)-1);
        return Math.Max(result,current);
    }
}
