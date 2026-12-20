namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        void EmitProfileNames()
        {
            H("#ifdef SGL_STUDIO_PREVIEW\n#define STUDIO_PROFILE_NAMES 1\nconst char *ui_profile_name(const void *object);\n#endif");
            C("#ifdef SGL_STUDIO_PREVIEW");
            C("/** @brief 查询绘制对象名称。\n * @details 只比较当前工程对象地址，仿真进程使用。\n * @param[in] object 当前绘制的有效对象地址。\n * @return 工程标识或空指针。\n * @note 仅在 UI 线程调用。\n */");
            C("const char *ui_profile_name(const void *object)\n{");
            foreach (var widget in widgets)
                C($"    if (object == {names[widget]}) return \"{Id(widget)}\";");
            C("    return 0;\n}\n#endif");
        }
    }
}
