using System.Collections.Generic;
using NUnit.Framework;
using GamifyHumanAI.Data;

namespace GamifyHumanAI.Tests
{
    public class JourneyServiceTests
    {
        private const long Now = 1700000000L;

        [Test]
        public void CreateNewJourney_ShouldCreateRootNode()
        {
            var state = CreateJourneyWithOneRole();

            Assert.IsNotNull(state);
            Assert.IsFalse(string.IsNullOrWhiteSpace(state.rootNodeId));

            var root = JourneyQueryService.GetRootNode(state);
            Assert.IsNotNull(root);
            Assert.AreEqual(state.rootNodeId, root.nodeId);
            Assert.IsTrue(string.IsNullOrWhiteSpace(root.parentId));
            Assert.IsTrue(root.isLeaf);
        }

        [Test]
        public void AddChildNode_ShouldTurnParentIntoNonLeaf()
        {
            var state = CreateJourneyWithOneRole();
            var root = JourneyQueryService.GetRootNode(state);

            var child = JourneyMutationService.AddChildNode(
                state,
                root.nodeId,
                "Child A",
                "Child Desc",
                Now + 1);

            Assert.IsNotNull(child);
            Assert.AreEqual(1, root.childrenIds.Count);
            Assert.IsFalse(root.isLeaf);
            Assert.AreEqual(root.nodeId, child.parentId);
            Assert.AreEqual(1, child.depth);
        }

        [Test]
        public void ExpandLeafNodeToChildren_ShouldAddAllChildrenInSingleMutation()
        {
            var state = CreateJourneyWithOneRole();
            var root = JourneyQueryService.GetRootNode(state);

            var branch = JourneyMutationService.AddChildNode(
                state,
                root.nodeId,
                "Branch",
                "Branch Desc",
                Now + 1);

            var drafts = new List<JourneyMutationService.ChildDraft>
            {
                new JourneyMutationService.ChildDraft { title = "Subtask 1", description = "Desc 1" },
                new JourneyMutationService.ChildDraft { title = "Subtask 2", description = "Desc 2" },
            };

            int eventCountBeforeExpand = state.eventLog.Count;
            var added = JourneyMutationService.ExpandLeafNodeToChildren(
                state,
                branch.nodeId,
                drafts,
                Now + 2);

            Assert.AreEqual(2, added.Count);
            Assert.AreEqual(2, branch.childrenIds.Count);
            Assert.IsFalse(branch.isLeaf);
            Assert.AreEqual(2, branch.leafCount);
            Assert.AreEqual(2, root.leafCount);
            Assert.AreEqual(eventCountBeforeExpand + 2, state.eventLog.Count);
        }

        [Test]
        public void EditLeafNode_ShouldOnlyAllowLeaf()
        {
            var state = CreateJourneyWithOneRole();
            var root = JourneyQueryService.GetRootNode(state);

            var child = JourneyMutationService.AddChildNode(
                state,
                root.nodeId,
                "Child A",
                "Old Desc",
                Now + 1);

            bool editLeafOk = JourneyMutationService.EditLeafNode(
                state,
                child.nodeId,
                "Child A Edited",
                "New Desc",
                Now + 2);

            bool editNonLeafOk = JourneyMutationService.EditLeafNode(
                state,
                root.nodeId,
                "Root Edited",
                "Should Fail",
                Now + 3);

            var editedChild = JourneyQueryService.GetNodeById(state, child.nodeId);
            Assert.IsTrue(editLeafOk);
            Assert.AreEqual("Child A Edited", editedChild.title);
            Assert.AreEqual("New Desc", editedChild.description);
            Assert.IsFalse(editNonLeafOk);
        }

        [Test]
        public void DeleteLeafNode_ShouldRemoveNodeAndUpdateParent()
        {
            var state = CreateJourneyWithOneRole();
            var root = JourneyQueryService.GetRootNode(state);

            var child = JourneyMutationService.AddChildNode(
                state,
                root.nodeId,
                "Child A",
                "Desc",
                Now + 1);

            bool deleteOk = JourneyMutationService.DeleteLeafNode(state, child.nodeId, Now + 2);

            Assert.IsTrue(deleteOk);
            Assert.IsNull(JourneyQueryService.GetNodeById(state, child.nodeId));
            Assert.AreEqual(0, root.childrenIds.Count);
            Assert.IsTrue(root.isLeaf);
        }

        [Test]
        public void AssignRoleToLeafNode_ShouldBindBothSides()
        {
            var state = CreateJourneyWithOneRole();
            var role = state.roles[0];
            var root = JourneyQueryService.GetRootNode(state);

            bool ok = JourneyMutationService.AssignRoleToLeafNode(
                state,
                role.roleId,
                root.nodeId,
                Now + 1);

            Assert.IsTrue(ok);
            Assert.AreEqual(role.roleId, root.assignedRoleId);
            Assert.AreEqual(root.nodeId, role.currentNodeId);
            Assert.AreEqual(RoleState.Working, role.roleState);
        }

        [Test]
        public void AssignRoleToLeafNode_ShouldRejectNonLeaf()
        {
            var state = CreateJourneyWithOneRole();
            var role = state.roles[0];
            var root = JourneyQueryService.GetRootNode(state);

            JourneyMutationService.AddChildNode(
                state,
                root.nodeId,
                "Child A",
                "Desc",
                Now + 1);

            bool ok = JourneyMutationService.AssignRoleToLeafNode(
                state,
                role.roleId,
                root.nodeId,
                Now + 2);

            Assert.IsFalse(ok);
            Assert.IsTrue(string.IsNullOrWhiteSpace(root.assignedRoleId));
            Assert.IsTrue(string.IsNullOrWhiteSpace(role.currentNodeId));
        }

        [Test]
        public void MarkLeafNodeCompleted_ShouldUpdateEvidenceAndRoleState()
        {
            var state = CreateJourneyWithOneRole();
            var role = state.roles[0];
            var root = JourneyQueryService.GetRootNode(state);

            JourneyMutationService.AssignRoleToLeafNode(state, role.roleId, root.nodeId, Now + 1);

            var evidence = new Evidence
            {
                sourceRoleId = role.roleId,
                quote = "Task done",
                rule = "manual_check",
                confidence = 0.95f
            };

            bool ok = JourneyMutationService.MarkLeafNodeCompleted(state, root.nodeId, evidence, Now + 2);

            Assert.IsTrue(ok);
            Assert.AreEqual(NodeStatus.completed, root.status);
            Assert.IsNotNull(root.evidence);
            Assert.AreEqual("Task done", root.evidence.quote);
            Assert.AreEqual(RoleState.FinishedWaitingClaim, role.roleState);
        }

        [Test]
        public void ClaimCompletedRoleReward_ShouldResetRole()
        {
            var state = CreateJourneyWithOneRole();
            var role = state.roles[0];
            var root = JourneyQueryService.GetRootNode(state);

            role.spawnedInWalkingScene = true;
            JourneyMutationService.AssignRoleToLeafNode(state, role.roleId, root.nodeId, Now + 1);
            JourneyMutationService.MarkLeafNodeCompleted(state, root.nodeId, new Evidence
            {
                sourceRoleId = role.roleId,
                quote = "Done",
                rule = "manual_check",
                confidence = 0.9f
            }, Now + 2);

            bool ok = JourneyMutationService.ClaimCompletedRoleReward(state, role.roleId, Now + 3);

            Assert.IsTrue(ok);
            Assert.IsTrue(string.IsNullOrWhiteSpace(role.currentNodeId));
            Assert.AreEqual(RoleState.Idle, role.roleState);
            Assert.IsFalse(role.spawnedInWalkingScene);
        }

        [Test]
        public void ValidateTree_ShouldRejectMultipleRoots()
        {
            var state = CreateJourneyWithOneRole();

            state.roadmap.Add(new RoadmapNode
            {
                nodeId = "fake-root-2",
                title = "Fake Root",
                order = 1,
                status = NodeStatus.unlocked,
                parentId = null,
                childrenIds = new List<string>(),
                depth = 0,
                isLeaf = true,
                leafCount = 1,
                isEditable = true,
                isDeletable = false,
                isExpandable = true
            });

            var result = JourneyValidator.ValidateTree(state);

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(result.Errors.Count > 0);
        }

        [Test]
        public void ValidateRoleAssignments_ShouldRejectAssignedNonLeaf()
        {
            var state = CreateJourneyWithOneRole();
            var role = state.roles[0];
            var root = JourneyQueryService.GetRootNode(state);

            // 先把 root 变成非叶子
            JourneyMutationService.AddChildNode(state, root.nodeId, "Child A", "Desc", Now + 1);
            // 构造非法数据：非叶子节点带 assignedRoleId
            root.assignedRoleId = role.roleId;

            var result = JourneyValidator.ValidateRoleAssignments(state);

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(result.Errors.Count > 0);
        }

        private static JourneyState CreateJourneyWithOneRole()
        {
            var role = new Role
            {
                roleId = "role-1",
                name = "Tutor AI",
                avatarKey = "avatar_tutor",
                windowBinding = new WindowBinding
                {
                    windowId = "win-1",
                    titleHint = "ChatGPT"
                },
                roleState = RoleState.Idle,
                lastUpdateAt = Now
            };

            return JourneyFactory.CreateNewJourney(
                "Journey A",
                "Learn Unity",
                new List<Role> { role },
                Now);
        }
    }
}
