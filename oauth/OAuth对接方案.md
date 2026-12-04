# 知乎 OAuth 对接方案

> 来源：知乎数据开放平台《知乎 OAuth 应用集成》《Bearer 鉴权说明》官方文档
> 核对时间：2026-11-12（通过 developer.zhihu.com 文档中心直接读取）

---

## 一、先分清两套凭证

官方文档里明确区分了两件事，容易混淆：

| | Access Secret | OAuth（app_id + app_key） |
|---|---|---|
| 用途 | 调通用数据 API、查**自己**的数据 | 知乎作为**第三方登录**，读**授权用户**的个人信息 |
| 获取方式 | 开放平台个人中心自助创建 | 发邮件申请，人工审核 |
| 鉴权头 | `Authorization: Bearer <access_secret>` + `X-Request-Timestamp` | 换取 `access_token` 后使用 |

官方原文：

> 知乎 OAuth 能力是为了集成知乎作为三方登录功能与获取授权用户下的个人信息而使用，如果您只是为了使用知乎数据开放平台上的通用 API 以及查看自己的相关数据，则无需接入，可以直接使用开放平台个人中心创建的 Access Secret 进行调用。

**对本项目的含义**：围读里用到的知乎搜索、热榜等通用能力，用 Access Secret 即可，**不必等 OAuth 审核**。只有「读取登录用户自己的创作内容」才需要 OAuth。两条线可以并行推进，不互相阻塞。

---

## 二、申请凭证

| 项 | 内容 |
|---|---|
| 邮箱 | `openplatform@zhihu.com` |
| 主题 | `<公司/组织/产品名称>申请接入知乎 OAuth 服务` |

必填材料（官方列举）：

1. 应用名称
2. 应用简介
3. 应用图标，分辨率 ≥ 256×256，**附件形式**发送
4. 授权回调地址 URL（`redirect_uri`）
5. 申请人姓名
6. 申请人手机号
7. 申请人知乎个人中心地址
8. 申请获取用户权限（多选）：A. 邮箱　B. 手机　C. 公开内容（个人创作内容、关注用户列表、公开收藏夹）

> 官方提醒：申请的权限会在用户授权时展示给用户二次确认，请谨慎选择。

**我们的选择：只申请 C（公开内容）。** 不申请邮箱和手机——产品不做任何触达，多要一项就多一道用户犹豫，授权转化率反而降低。这一点在路演被问到隐私时也是可讲的论据。

---

## 三、授权流程（标准 Authorization Code Flow）

```
① 用户点「用知乎登录」
   ↓
② 跳转 https://openapi.zhihu.com/authorize
        ?redirect_uri={redirect_uri}&app_id={app_id}&response_type=code
   ↓
③ 用户在知乎登录并确认授权
   ↓
④ 重定向回 {redirect_uri}?authorization_code={authorization_code}
   ↓
⑤ 后端用 code 换 access_token
   ↓
⑥ 用 access_token 调「获取用户信息」接口
```

注意第 ④ 步：知乎回调带的参数名是 **`authorization_code`**，不是通常的 `code`。按常规写法取 `req.query.code` 会取到空值。

### 换取 access_token

| 说明 | 值 |
|---|---|
| URL | `https://openapi.zhihu.com/access_token` |
| Method | `POST` |
| Content-Type | `application/x-www-form-urlencoded` |

请求参数：

| 参数 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `app_id` | string | 是 | 申请获得 |
| `app_key` | string | 是 | 申请获得 |
| `grant_type` | string | 是 | 固定值 `authorization_code` |
| `redirect_uri` | string | 是 | 必须与申请时填写的完全一致 |
| `code` | string | 是 | 第 ④ 步拿到的 `authorization_code` |

成功响应：

```json
{
  "access_token": "xxx",
  "token_type": "Bearer",
  "expires_in": 3600
}
```

`expires_in` 单位为秒，即 **1 小时**。官方文档中未列出 `refresh_token` 字段，按现有信息应假定令牌到期后需要用户重新授权；若业务需要长期有效，应在申请邮件中一并询问。

### 安全要求

官方明确：

> `authorization_code` 的交换和 `access_token` 的使用应在应用后端完成，避免泄露 `app_key` 和用户令牌。

因此 `app_key` 不得出现在前端代码、仓库或演示录屏中。

---

## 四、对本项目的落地安排

### 现状

当前 demo（`demo/peinikanshan-demo.html`）是**纯前端离线原型**，无后端、无网络请求，围读与圆桌均为预置示例数据。OAuth 要求后端换取令牌，因此**不能直接加进现有 demo**。

### 分阶段

| 阶段 | 做什么 | 依赖 |
|---|---|---|
| 现在 | 发出申请邮件，等待审核 | 无 |
| 并行 | 用 Access Secret 跑通知乎搜索/热榜，给考据山接真实检索 | 个人中心自助创建 |
| 拿到 app_id 后 | 起一个最小后端：`/auth/zhihu`（跳转）+ `/auth/zhihu/callback`（换 token） | 域名 + HTTPS |
| 路演 | 讲授权登录 + 读公开创作内容的愿景 | — |

### 与文档既有决策的关系

`00-决策记录` 的关键取舍表里写着：

> OAuth｜路演讲，MVP 不做｜48 小时内接授权

这次申请不推翻该决策——**申请和实现是两件事**。提前申请是因为审核需要时间，拿到凭证后是否接入 48 小时 MVP 仍按原判断：**不接**，demo 保持离线可跑，避免现场依赖网络和第三方服务。

### 一个必须提前确认的风险

`redirect_uri` 在申请时就要定死，且换 token 时必须完全一致。如果最终部署域名未定，建议：

- 先用一个已确定、可长期持有的域名；
- 或在邮件中说明开发阶段回调地址，并询问后续变更流程。

临时用 `localhost` 作为申请地址风险较高——线上环境换域名可能需要重新申请。

---

## 五、待办

- [ ] 确定 `redirect_uri`（阻塞发信）
- [ ] 做应用图标 ≥256×256 PNG（可复用五只白狐剪影中的一张）
- [ ] 填申请人姓名、手机号、知乎主页
- [ ] 发送申请邮件
- [ ] 并行：开放平台个人中心创建 Access Secret，跑通一个通用接口
- [ ] 收到凭证后：`app_key` 存入环境变量，不入仓库
