namespace Hlsx.Language.Materials;

public enum ShaderParamRole
{
    User = 0,   // real, user-editable b0 parameter -> Inspector
    Auto,       // auto param the user declared in their cbuffer -> Environment
    Global,     // injected _Globals (b1) field -> Environment
    Draw,       // injected ShaderUIDrawGlobals (b3) field -> Environment
}