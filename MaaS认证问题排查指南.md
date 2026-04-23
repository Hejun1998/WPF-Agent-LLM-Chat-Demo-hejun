# ChatDemo MaaS 认证问题排查指南

## 🔍 问题现象

从日志看到：
```json
{"code":999,"msg":"账号或密码错误","data":null}
```

## ✅ 已优化的内容

### 1. 添加了密码长度调试日志

现在在保存配置和设置认证信息时，会记录：
- Password 长度
- Password 是否为空

**注意：不会记录实际密码内容，保证安全！**

### 2. 修复了认证失败的异常处理

**之前的问题**：
- 当认证失败返回 `{"code":999,"msg":"账号或密码错误","data":null}` 时
- 代码尝试访问 `data.token`，但 `data` 是 `null`
- 导致 confusing 的异常：`The requested operation requires an element of type 'Object', but the target element has type 'Null'.`

**现在的改进**：
- ✅ 先检查响应中是否有 `code` 字段
- ✅ 如果 `code != 0 && code != 200`，直接抛出明确的错误
- ✅ 如果 `data` 为 `null`，给出清晰的提示
- ✅ 显示具体的错误信息（如"账号或密码错误"）

**现在的错误提示**：
```
认证失败：账号或密码错误 (Code: 999)
```

---

## 📋 排查步骤

### 第一步：查看密码是否被正确保存

重新配置平台后，查看日志文件 `%APPDATA%\EmbeddedGPT\Logs\MaasLog_今天日期.txt`

搜索：
```
[配置] 保存 MaaS 平台配置
```

应该看到：
```
[配置] 保存 MaaS 平台配置
  - Password 长度: 8    ← 这里应该是你密码的实际长度
  - Password 是否为空: False
```

**如果看到**：
- ❌ `Password 长度: 0` → 密码没有被正确获取
- ❌ `Password 是否为空: True` → 密码为空

**这说明 PasswordBox 没有正确传递密码！**

---

### 第二步：查看 SetAuthInfo 调用时的密码

搜索：
```
设置认证信息
```

应该看到：
```
设置认证信息：Endpoint=http://bcodev.teg.cn/devapi/auth/form, Username=20230254, Domain=LOCAL, TenantId=bco-ai
  - Password 长度: 8    ← 这里应该和上面一致
  - Password 是否为空: False
```

**如果这里的密码长度为 0，说明配置保存有问题。**

---

### 第三步：确认密码是否正确

#### 方法 1：在其他系统验证
尝试用同样的用户名和密码登录其他系统（如内网门户、邮箱等），确认密码是正确的。

#### 方法 2：联系管理员
联系 MaaS 平台管理员，确认：
- 你的工号（20230254）是否正确
- 密码是否需要重置
- 认证端点地址是否正确

#### 方法 3：测试不同的密码格式
有些系统对密码有特殊要求：
- 是否包含特殊字符？
- 是否有大小写要求？
- 是否有长度限制？

---

## 🛠️ 常见问题及解决方案

### 问题 1: Password 长度为 0

**原因**：WPF 的 PasswordBox 出于安全考虑，Password 属性可能无法正确获取。

**解决方案**：

1. **确保在编辑模式下重新输入密码**
   - 打开 PlatformEditDialog
   - 即使之前保存过密码，也要重新输入一次
   - 点击确定保存

2. **检查 PlatformEditDialog.xaml.cs**
   
   确认 Password 属性定义：
   ```csharp
   public string Password => PasswordBox.Password;
   ```
   
   **注意**：这里没有 `.Trim()`，因为密码可能有前后空格（虽然不推荐）。

3. **手动测试 PasswordBox**
   
   在 PlatformEditDialog 的 OkButton_Click 中添加临时调试：
   ```csharp
   private void OkButton_Click(object sender, RoutedEventArgs e)
   {
       // 临时调试
       System.Diagnostics.Debug.WriteLine($"PasswordBox.Password 长度: {PasswordBox.Password?.Length ?? 0}");
       System.Diagnostics.Debug.WriteLine($"PasswordBox.Password 内容: '{PasswordBox.Password}'");
       
       // ... 其他验证逻辑
   }
   ```

---

### 问题 2: 密码正确但仍然认证失败

**可能原因**：

1. **认证端点地址错误**
   - 当前：`http://bcodev.teg.cn/devapi/auth/form`
   - 确认这个地址是否正确
   - 可能需要改为：`http://maas.teg.cn/gateway/1/auth/login`

2. **Domain 或 TenantId 错误**
   - 当前：Domain = "LOCAL", TenantId = "bco-ai"
   - 确认这些值是否正确

3. **用户名格式错误**
   - 当前：`20230254`
   - 确认是否需要加域名后缀（如 `20230254@teg.cn`）

4. **密码过期或被锁定**
   - 联系管理员确认账户状态

---

### 问题 3: 网络问题

**检查**：
1. 能否 ping 通认证服务器？
   ```powershell
   ping bcodev.teg.cn
   ```

2. 能否访问认证端点？
   ```powershell
   Test-NetConnection bcodev.teg.cn -Port 80
   ```

3. 是否需要代理？
   - 如果在内网，可能需要配置代理

---

## 📊 完整的诊断流程

### 1. 重新配置平台

1. 删除现有的"内部 MaaS"平台
2. 重新添加：
   - 平台名称：内部 MaaS
   - 基础端点：`http://aicotst.teg.cn`
   - 认证类型：Token
   - 认证端点：`http://bcodev.teg.cn/devapi/auth/form`
   - 用户名：`20230254`
   - **密码：仔细输入你的密码**
   - Domain：`LOCAL`
   - TenantId：`bco-ai`
   - ChatEndpoint：`/gateway/api/v1/router/stream`

3. 点击确定保存

### 2. 查看配置日志

打开日志文件，搜索 `[配置] 保存 MaaS 平台配置`

确认：
- ✅ Password 长度 > 0
- ✅ Password 是否为空: False

### 3. 添加智能体

1. 选中"内部 MaaS"平台
2. 点击"添加智能体"
3. 填写：
   - 智能体名称：默认 MaaS 智能体
   - AppKey：（留空或填写）
   - **AgentId：2003338416455942144**
4. 点击确定

### 4. 发送测试消息

1. 选择"内部 MaaS - 默认 MaaS 智能体"
2. 发送消息：`HI`
3. 查看日志

### 5. 分析日志

**成功的日志**：
```
[步骤1] 开始获取 Token...
[步骤1] 获取 Token 成功，Token 长度: xxx
[步骤2] 构建请求体...
[MaasAgentClient] 发送请求到: http://aicotst.teg.cn/gateway/api/v1/router/stream
```

**失败的日志**：
```
[步骤1] 开始获取 Token...
认证失败：账号或密码错误 (Code: 999)
```

---

## 🎯 最可能的原因

根据经验，**99% 的情况是以下原因之一**：

### 1. 密码确实错误（最常见）
- 解决：重新输入正确的密码
- 验证：在其他系统用同样密码登录

### 2. PasswordBox 没有正确获取密码
- 解决：在编辑模式下重新输入密码
- 验证：查看日志中的 Password 长度

### 3. 认证端点地址错误
- 解决：确认正确的认证 API 地址
- 验证：联系 MaaS 平台管理员

---

## 📞 需要帮助？

如果以上步骤都无法解决问题，请提供：

1. **完整的日志文件**
   - 位置：`%APPDATA%\EmbeddedGPT\Logs\MaasLog_今天日期.txt`
   - 从 `[配置] 保存 MaaS 平台配置` 到认证失败的所有内容

2. **配置文件**
   - 位置：`d:\hejun\AI Copilot\ChatDemo\bin\Debug\net8.0-windows\agents.json`
   - 注意：可以先删除 Password 字段再分享

3. **错误截图**
   - 如果有 UI 上的错误提示

4. **环境信息**
   - 是否在内网？
   - 是否需要代理？
   - 其他系统是否能正常访问 MaaS 平台？

---

## ✅ 总结

**优化后的改进**：
1. ✅ 添加了密码长度调试日志
2. ✅ 修复了认证失败的异常处理
3. ✅ 提供清晰的错误提示

**下一步**：
1. 重新运行 ChatDemo
2. 重新配置平台（确保密码正确输入）
3. 查看日志中的 Password 长度
4. 如果长度为 0，说明 PasswordBox 有问题
5. 如果长度 > 0 但仍失败，说明密码确实错误或认证端点有问题

祝顺利！🎉
