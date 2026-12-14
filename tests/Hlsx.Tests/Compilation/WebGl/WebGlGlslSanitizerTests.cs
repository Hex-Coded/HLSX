using Hlsx.Language.Compilation.WebGl;
using Xunit;

namespace Hlsx.Language.Tests.Compilation.WebGl;

public sealed class WebGlGlslSanitizerTests
{
    [Fact]
    public void StageInterfaceNormalizationLinksByLocationAndRetainsLegalOutputLocations()
    {
        const string vertex = """
#version 300 es
layout(location = 0) out vec2 vertexUV;
layout(location = 1) flat out int vertexId;
void main() { vertexUV = vec2(0.5); vertexId = gl_VertexIndex; gl_Position = vec4(0.0); }
""";
        const string fragment = """
#version 300 es
layout(location = 0) in vec2 pixelUV;
layout(location = 1) flat in int pixelId;
layout(location = 0) out vec4 fragmentColor;
void main() { fragmentColor = vec4(pixelUV, float(pixelId), 1.0); }
""";

        (string vertexSource, string fragmentSource) = WebGlGlslSanitizer.NormalizeVertexFragment(vertex, fragment);

        Assert.Contains("out vec2 pixelUV;", vertexSource, StringComparison.Ordinal);
        Assert.Contains("flat out int pixelId;", vertexSource, StringComparison.Ordinal);
        Assert.DoesNotContain("vertexUV", vertexSource, StringComparison.Ordinal);
        Assert.DoesNotContain("vertexId", vertexSource, StringComparison.Ordinal);
        Assert.Contains("gl_VertexID", vertexSource, StringComparison.Ordinal);
        Assert.Contains("in vec2 pixelUV;", fragmentSource, StringComparison.Ordinal);
        Assert.Contains("flat in int pixelId;", fragmentSource, StringComparison.Ordinal);
        Assert.Contains("layout(location = 0) out vec4 fragmentColor;", fragmentSource, StringComparison.Ordinal);
        Assert.DoesNotContain("layout(location = 0) in", fragmentSource, StringComparison.Ordinal);
    }

    [Fact]
    public void SpirvCrossBaseInstanceShimLowersOnlyTheSupportedZeroBaseDrawExpression()
    {
        const string vertex = """
#version 300 es
#extension GL_ARB_shader_draw_parameters : enable
#ifdef GL_ARB_shader_draw_parameters
#define SPIRV_Cross_BaseInstance gl_BaseInstanceARB
#else
uniform int SPIRV_Cross_BaseInstance;
#endif
layout(location = 0) out vec2 vertexUV;
void main() { int instance = (gl_InstanceID + SPIRV_Cross_BaseInstance); vertexUV = vec2(float(instance)); gl_Position = vec4(0.0); }
""";
        const string fragment = """
#version 300 es
layout(location = 0) in vec2 pixelUV;
layout(location = 0) out vec4 color;
void main() { color = vec4(pixelUV, 0.0, 1.0); }
""";

        (string vertexSource, string fragmentSource) = WebGlGlslSanitizer.NormalizeVertexFragment(vertex, fragment);

        Assert.Contains("int instance = gl_InstanceID;", vertexSource, StringComparison.Ordinal);
        Assert.DoesNotContain("SPIRV_Cross_BaseInstance", vertexSource, StringComparison.Ordinal);
        Assert.DoesNotContain("gl_BaseInstanceARB", vertexSource, StringComparison.Ordinal);
        Assert.DoesNotContain("GL_ARB_shader_draw_parameters", vertexSource, StringComparison.Ordinal);
        Assert.Contains("in vec2 pixelUV;", fragmentSource, StringComparison.Ordinal);
    }

    [Fact]
    public void DirectVulkanArbDrawOffsetsAreLoweredOnlyAsPairedZeroBaseIndices()
    {
        const string vertex = """
#version 300 es
#extension GL_ARB_shader_draw_parameters : require
layout(location = 0) out vec2 vertexUV;
void main() { int vertex = gl_VertexIndex - gl_BaseVertexARB; int instance = gl_InstanceIndex - gl_BaseInstanceARB; int secondInstance = gl_InstanceID + gl_BaseInstanceARB; vertexUV = vec2(float(vertex), float(instance + secondInstance)); gl_Position = vec4(0.0); }
""";
        const string fragment = """
#version 300 es
layout(location = 0) in vec2 pixelUV;
void main() {}
""";
        var (vertexSource, _) = WebGlGlslSanitizer.NormalizeVertexFragment(vertex, fragment);
        Assert.Contains("int vertex = gl_VertexID;", vertexSource, StringComparison.Ordinal);
        Assert.Contains("int instance = gl_InstanceID;", vertexSource, StringComparison.Ordinal);
        Assert.Contains("int secondInstance = gl_InstanceID;", vertexSource, StringComparison.Ordinal);
        Assert.DoesNotContain("GL_ARB_shader_draw_parameters", vertexSource, StringComparison.Ordinal);
        Assert.DoesNotContain("gl_BaseVertexARB", vertexSource, StringComparison.Ordinal);
        Assert.DoesNotContain("gl_BaseInstanceARB", vertexSource, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => WebGlGlslSanitizer.NormalizeVertexFragment("#version 300 es\nvoid main() { int offset = gl_BaseVertexARB; }", fragment));
        Assert.Throws<InvalidOperationException>(() => WebGlGlslSanitizer.NormalizeVertexFragment("#version 300 es\nvoid main() { int offset = gl_BaseInstanceARB; }", fragment));
    }

    [Fact]
    public void SpirvCrossAlternativeShimLayoutIsRecognizedWithoutAllowingIndependentBaseOffsets()
    {
        const string vertex = """
#version 300 es
#extension GL_ARB_shader_draw_parameters : enable
#if defined(GL_ARB_shader_draw_parameters)

#define SPIRV_Cross_BaseInstance gl_BaseInstanceARB
#else
// A fallback supplied by SPIRV-Cross.
uniform int SPIRV_Cross_BaseInstance;
#endif
void main() { int instance = (gl_InstanceID + SPIRV_Cross_BaseInstance); gl_Position = vec4(float(instance)); }
""";
        var (vertexSource, _) = WebGlGlslSanitizer.NormalizeVertexFragment(vertex, "#version 300 es\nvoid main() {}");
        Assert.Contains("int instance = gl_InstanceID;", vertexSource, StringComparison.Ordinal);
        Assert.DoesNotContain("gl_BaseInstanceARB", vertexSource, StringComparison.Ordinal);
        Assert.DoesNotContain("SPIRV_Cross_BaseInstance", vertexSource, StringComparison.Ordinal);
        Assert.DoesNotContain("GL_ARB_shader_draw_parameters", vertexSource, StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyExtensionGuardCanBeRemovedWithoutAffectingStageOutput()
    {
        const string vertex = """
#version 300 es
#ifdef GL_ARB_shader_draw_parameters
#extension GL_ARB_shader_draw_parameters : enable
#endif
void main() { gl_Position = vec4(0.0); }
""";
        var (vertexSource, _) = WebGlGlslSanitizer.NormalizeVertexFragment(vertex, "#version 300 es\nvoid main() {}");
        Assert.Contains("gl_Position", vertexSource, StringComparison.Ordinal);
        Assert.DoesNotContain("GL_ARB_shader_draw_parameters", vertexSource, StringComparison.Ordinal);
    }

    [Fact]
    public void UnrecognizedDrawParametersPreprocessorGuardIsRejected()
    {
        string vertex = "#version 300 es\n#ifdef GL_ARB_shader_draw_parameters\n#define CUSTOM_OFFSET gl_BaseInstanceARB\n#endif\nvoid main() {}";
        Assert.Throws<InvalidOperationException>(() => WebGlGlslSanitizer.NormalizeVertexFragment(vertex, "#version 300 es\nvoid main() {}"));
    }

    [Fact]
    public void SpirvCrossBaseInstanceShimRejectsIndependentBaseAccess()
    {
        const string vertex = """
#version 300 es
#ifdef GL_ARB_shader_draw_parameters
#define SPIRV_Cross_BaseInstance gl_BaseInstanceARB
#else
uniform int SPIRV_Cross_BaseInstance;
#endif
void main() { int instance = (gl_InstanceID + SPIRV_Cross_BaseInstance); int baseInstance = SPIRV_Cross_BaseInstance; gl_Position = vec4(float(instance + baseInstance)); }
""";
        Assert.Throws<InvalidOperationException>(() => WebGlGlslSanitizer.NormalizeVertexFragment(vertex, "#version 300 es\nvoid main() {}"));
        Assert.Throws<InvalidOperationException>(() => WebGlGlslSanitizer.NormalizeVertexFragment("#version 300 es\nvoid main() { int baseInstance = gl_BaseInstanceARB; }", "#version 300 es\nvoid main() {}"));
    }

    [Fact]
    public void StageInterfaceNormalizationRejectsIncompatibleVaryings()
    {
        const string vertex = "#version 300 es\nlayout(location = 0) out vec2 vertexUV;";
        const string fragment = "#version 300 es\nlayout(location = 0) in vec3 pixelUV;";
        Assert.Throws<InvalidOperationException>(() => WebGlGlslSanitizer.NormalizeVertexFragment(vertex, fragment));
    }

    [Fact]
    public void FragmentNormalizationRetainsLegalLayoutsAndUsesAuthorCoordinates()
    {
        const string source = "#version 300 es\nprecision highp float;\nlayout(std140, binding = 1, , set = 0) uniform Globals { float time; };\nvoid main() { vec4 pixel = gl_FragCoord; }";
        string normalized = WebGlGlslSanitizer.NormalizeFragment(source);
        Assert.Contains("layout(std140) uniform Globals", normalized, StringComparison.Ordinal);
        Assert.Contains("uniform highp float hlslxViewportHeight;", normalized, StringComparison.Ordinal);
        Assert.Contains("(hlslxViewportHeight) - (gl_FragCoord.y)", normalized, StringComparison.Ordinal);
        Assert.Contains("vec4 pixel = HlslxTopLeftFragCoord();", normalized, StringComparison.Ordinal);
        Assert.Equal(normalized, WebGlGlslSanitizer.NormalizeFragment(normalized));
    }
}
