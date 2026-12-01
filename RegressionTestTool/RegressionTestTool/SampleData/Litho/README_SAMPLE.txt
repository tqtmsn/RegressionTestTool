最小可运行示例说明

1) 当前默认 Case.xml 指向 Tc000\CaseConfig.xml。
   该配置不包含 StepDetails，不依赖 Oracle / RV，可用于先验证程序流程（加载区域、统计Case、写CSV）。

2) Tc000 目录内已提供样例 step 文件：
   - 00.Setup.sql
   - 01.Tc000_R2R_REQ_PARAMDATA.xml
   - 01.Tc000_R2R_RPY_PARAMDATA.txt

3) 业务约束：每个 TestCase 目录只有一个 CaseConfig.xml。
   如果你要执行步骤，请直接把 StepDetails 配在该 CaseConfig.xml 中，
   并在 App.config 中补齐 Oracle 与 RV 参数（DLL 默认从 bin\Debug 加载）。

4) 当前 App.config 已把 AreaRootPath 指向：
   .\SampleData\Litho
   结果 CSV 默认输出到：
   .\Result\Litho_TestResult.csv
