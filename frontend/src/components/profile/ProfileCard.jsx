import { Avatar, Badge, Box, Button, Flex, Heading, HStack, Icon, SimpleGrid, Text } from "@chakra-ui/react";
import { FaBirthdayCake, FaEnvelope, FaPen, FaPhone, FaUser } from "react-icons/fa";
import { useTranslation } from "react-i18next";

function InfoItem({ icon, label, value }) {
  return (
    <HStack spacing={3} align="flex-start">
      <Flex boxSize={9} borderRadius="lg" bg="brand.50" color="brand.500" align="center" justify="center" flexShrink={0}>
        <Icon as={icon} />
      </Flex>
      <Box minW={0}>
        <Text fontSize="xs" color="gray.500" textTransform="uppercase" letterSpacing="wider">
          {label}
        </Text>
        <Text fontWeight="medium" noOfLines={1}>
          {value || "—"}
        </Text>
      </Box>
    </HStack>
  );
}

// Profile header: banner, avatar, name, role and contact details.
const ProfileCard = ({ user, onEdit, formatDate }) => {
  const { t } = useTranslation();
  const fullName = `${user.firstName ?? ""} ${user.lastName ?? ""}`.trim() || user.userName;

  return (
    <Box bg="white" borderRadius="card" boxShadow="card" overflow="hidden">
      <Box h={{ base: "90px", md: "120px" }} bgGradient="linear(120deg, brand.800, brand.500 60%, accent.400)" />
      <Box px={{ base: 5, md: 8 }} pb={6}>
        <Flex
          direction={{ base: "column", md: "row" }}
          align={{ base: "flex-start", md: "flex-end" }}
          justify="space-between"
          gap={4}
          mt={{ base: -10, md: -12 }}
        >
          <Flex align="flex-end" gap={4}>
            <Avatar
              size="2xl"
              name={fullName}
              src={user.image}
              borderWidth="4px"
              borderColor="white"
              boxShadow="lg"
            />
            <Box pb={2}>
              <Heading size="lg">{fullName}</Heading>
              <HStack spacing={2} mt={1}>
                <Badge colorScheme="brand" borderRadius="full" px={2} textTransform="capitalize">
                  {t(`profile.role.${user.role}`, { defaultValue: user.role })}
                </Badge>
                <Text fontSize="sm" color="gray.500">
                  {t("profile.memberSince", { date: formatDate(user.registeredAt) })}
                </Text>
              </HStack>
            </Box>
          </Flex>
          <Button leftIcon={<FaPen />} variant="outline" onClick={onEdit} mb={2}>
            {t("profile.edit")}
          </Button>
        </Flex>

        <SimpleGrid columns={{ base: 1, sm: 2, lg: 4 }} spacing={5} mt={8}>
          <InfoItem icon={FaEnvelope} label={t("auth.email")} value={user.email} />
          <InfoItem icon={FaPhone} label={t("auth.phone")} value={user.phoneNumber} />
          <InfoItem icon={FaUser} label={t("auth.username")} value={user.userName} />
          <InfoItem icon={FaBirthdayCake} label={t("auth.birthdate")} value={formatDate(user.birthDate)} />
        </SimpleGrid>
      </Box>
    </Box>
  );
};

export default ProfileCard;
